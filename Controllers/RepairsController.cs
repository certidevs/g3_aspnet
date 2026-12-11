using G3AspNet.Authorization;
using G3AspNet.Data;
using G3AspNet.Models;
using G3AspNet.Models.Enum;
using System.Diagnostics;
using G3AspNet.Services.Invoices;
using G3AspNet.Services.Observability;
using G3AspNet.Utilities;
using G3AspNet.ViewModels.Repairs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace G3AspNet.Controllers;

[Authorize]
/// <summary>Gestiona la consulta, creación, edición y eliminación de reparaciones con autorización por recurso.</summary>
public class RepairsController : Controller
{
    private const string InvalidMechanic = "El mecánico seleccionado no existe o no tiene el rol de mecánico.";

    private readonly ApplicationDbContext context;
    private readonly UserManager<ApplicationUser> userManager;
    private readonly IAuthorizationService authorizationService;

    public RepairsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IAuthorizationService authorizationService)
    {
        this.context = context;
        this.userManager = userManager;
        this.authorizationService = authorizationService;
    }

    private async Task PopulateDropdownsAsync(RepairFormViewModel? repair = null)
    {
        var vehicles = await context.Vehicles
            .OrderBy(v => v.LicensePlate)
            .Select(v => new { v.Id, Description = $"{v.LicensePlate} - {v.Brand} {v.Model}" })
            .ToListAsync();
        ViewBag.Vehicles = new SelectList(vehicles, "Id", "Description", repair?.VehicleId);

        var mechanics = (await userManager.GetUsersInRoleAsync(RoleNames.Mechanic)).ToList();

        // Al editar se conserva la cuenta ya asignada aunque haya dejado de ser mecánico.
        if (repair is { Id: > 0 } && mechanics.All(m => m.Id != repair.MechanicId))
        {
            var current = await context.Repairs
                .Where(r => r.Id == repair.Id && r.MechanicId == repair.MechanicId)
                .Select(r => r.Mechanic)
                .FirstOrDefaultAsync();
            if (current is not null)
            {
                mechanics.Add(current);
            }
        }

        ViewBag.Mechanics = new SelectList(mechanics.OrderBy(m => m.DisplayName ?? m.UserName).Select(m => new
        {
            m.Id,
            Name = m.DisplayName ?? m.UserName
        }), "Id", "Name", repair?.MechanicId);
    }

    /// <summary>Fecha UTC de la base en hora local y con la precisión de minutos del formulario.</summary>
    private static DateTime ToFormTime(DateTime utc)
    {
        var local = utc.ToLocalTime();
        return local.AddTicks(-(local.Ticks % TimeSpan.TicksPerMinute));
    }

    private async Task<bool> IsMechanicAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);
        return user is not null && await userManager.IsInRoleAsync(user, RoleNames.Mechanic);
    }

    /// <summary>
    /// Lista las reparaciones accesibles para el usuario actual, todas o solo las abiertas
    /// o las de un estado.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index(RepairStatus? status = null, bool open = false)
    {
        var query = context.Repairs.VisibleTo(User);

        if (status is not null)
        {
            query = query.Where(repair => repair.Status == status);
        }

        if (open)
        {
            query = query.OnlyOpen();
        }

        ViewData["Filter"] = status?.PluralLabel(forCustomer: !User.IsWorkshopStaff())
            ?? (open ? "Abiertas" : null);

        var repairs = await query
            .Include(repair => repair.Vehicle)
            .Include(repair => repair.Mechanic)
            .OrderByDescending(repair => repair.OpenedAt)
            .ToListAsync();

        return View(repairs);
    }

    /// <summary>Muestra el detalle de una reparación tras validar autorización sobre el recurso.</summary>
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var repair = await context.Repairs
            .Include(repair => repair.Vehicle)
            .Include(repair => repair.Mechanic)
            .Include(repair => repair.RepairParts)
            .ThenInclude(repairPart => repairPart.SparePart)
            .FirstOrDefaultAsync(repair => repair.Id == id);

        if (repair == null)
        {
            return NotFound();
        }

        var readAuth = await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Read);
        if (!readAuth.Succeeded)
        {
            return Forbid();
        }

        var canEdit = (await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Update)).Succeeded;
        var canDelete = (await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Delete)).Succeeded;
        var canAddWork = (await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.AddWork)).Succeeded;

        ViewBag.CanEdit = canEdit;
        ViewBag.CanDelete = canDelete;
        ViewBag.CanAddWork = canAddWork;

        if (canAddWork)
        {
            ViewBag.AvailableSpareParts = new SelectList(
                await context.SpareParts
                    .AsNoTracking()
                    .Where(sp => sp.Stock > 0)
                    .OrderBy(sp => sp.Name)
                    .Select(sp => new
                    {
                        sp.Id,
                        Description = $"{sp.Name} - {sp.Brand} (Stock: {sp.Stock} · {sp.UnitPrice:N2} €)"
                    })
                    .ToListAsync(),
                "Id",
                "Description");
        }

        return View(repair);
    }

    /// <summary>Descarga en PDF la factura de una reparación cerrada a la que se tenga acceso.</summary>
    [HttpGet]
    public async Task<IActionResult> Invoice(
        int id,
        [FromServices] IOptions<InvoiceOptions> options,
        [FromServices] TallerTelemetry telemetry)
    {
        var repair = await context.Repairs
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .ThenInclude(vehicle => vehicle.Owner)
            .Include(r => r.RepairParts)
            .ThenInclude(part => part.SparePart)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (repair == null)
        {
            return NotFound();
        }

        var readAuth = await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Read);
        if (!readAuth.Succeeded)
        {
            return Forbid();
        }

        if (!repair.IsClosed)
        {
            TempData["Error"] = "La factura estará disponible cuando la reparación esté completada.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var invoice = Services.Invoices.Invoice.FromRepair(repair, options.Value);

        // Generar el PDF es lo más costoso de la petición: tramo propio en la traza y métrica de duración.
        byte[] pdf;
        using (var activity = TallerTelemetry.ActivitySource.StartActivity("Generar factura PDF"))
        {
            activity?.SetTag("taller.repair.id", repair.Id);
            activity?.SetTag("taller.invoice.number", invoice.Number);
            var started = Stopwatch.GetTimestamp();
            pdf = InvoicePdf.Generate(invoice);
            telemetry.InvoiceGenerated(Stopwatch.GetElapsedTime(started));
        }

        return File(pdf, "application/pdf", $"factura-{invoice.Number}.pdf");
    }

    /// <summary>Muestra el formulario para dar de alta una nueva reparación.</summary>
    [HttpGet]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> Create()
    {
        var model = new RepairFormViewModel
        {
            CompletedAt = null,
            // El formulario trabaja en hora local; la base guarda UTC.
            OpenedAt = DateTime.Now,
            MechanicId = User.IsInRole(RoleNames.Admin) ? string.Empty : User.GetRequiredUserId(),
            HourlyRate = 45m
        };
        await PopulateDropdownsAsync(model);
        return View("Form", model);
    }

    /// <summary>Registra una nueva reparación usando DTO anti-overposting.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> Create(RepairFormViewModel model)
    {
        var isAdmin = User.IsInRole(RoleNames.Admin);
        if (!isAdmin)
        {
            // Un mecánico solo puede crear órdenes asignadas a sí mismo y con tarifa estándar.
            model.MechanicId = User.GetRequiredUserId();
            model.HourlyRate = 45m;
            ModelState.Remove(nameof(RepairFormViewModel.MechanicId));
            ModelState.Remove(nameof(RepairFormViewModel.HourlyRate));
        }
        else if (string.IsNullOrWhiteSpace(model.MechanicId))
        {
            ModelState.AddModelError(nameof(RepairFormViewModel.MechanicId), "Debes seleccionar un mecánico.");
        }

        if (!await context.Vehicles.AnyAsync(v => v.Id == model.VehicleId))
        {
            ModelState.AddModelError(nameof(RepairFormViewModel.VehicleId), "El vehículo seleccionado no existe.");
        }

        // El desplegable solo ofrece mecánicos, pero un POST manipulado puede enviar cualquier cuenta.
        if (!string.IsNullOrWhiteSpace(model.MechanicId) && !await IsMechanicAsync(model.MechanicId))
        {
            ModelState.AddModelError(nameof(RepairFormViewModel.MechanicId), InvalidMechanic);
        }

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model);
            return View("Form", model);
        }

        var repair = new Repair
        {
            VehicleId = model.VehicleId,
            MechanicId = model.MechanicId,
            RepairType = model.RepairType,
            Status = RepairStatus.Pending,
            Description = model.Description.Trim(),
            OpenedAt = model.OpenedAt.ToUniversalTime(),
            CompletedAt = null,
            MileageAtEntry = model.MileageAtEntry,
            LaborHours = model.LaborHours,
            HourlyRate = model.HourlyRate
        };

        context.Repairs.Add(repair);
        await context.SaveChangesAsync();

        TempData["Message"] = "Reparación creada correctamente.";
        return RedirectToAction(nameof(Details), new { id = repair.Id });
    }

    /// <summary>Muestra el formulario para editar una reparación existente tras validar el recurso.</summary>
    [HttpGet]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> Edit(int id)
    {
        var repair = await context.Repairs
            .Include(r => r.Vehicle)
            .Include(r => r.Mechanic)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (repair == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Update);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        var model = new RepairFormViewModel
        {
            Id = repair.Id,
            VehicleId = repair.VehicleId,
            MechanicId = repair.MechanicId,
            RepairType = repair.RepairType,
            Status = repair.Status,
            Description = repair.Description,
            OpenedAt = ToFormTime(repair.OpenedAt),
            CompletedAt = repair.CompletedAt,
            MileageAtEntry = repair.MileageAtEntry,
            LaborHours = repair.LaborHours,
            HourlyRate = repair.HourlyRate
        };

        ViewBag.IsClosed = repair.IsClosed;
        await PopulateDropdownsAsync(model);
        return View("Form", model);
    }

    /// <summary>Actualiza los datos permitidos de una reparación existente.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> Edit(int id, RepairFormViewModel model, bool confirmClosed = false)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var repair = await context.Repairs.FindAsync(id);
        if (repair == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Update);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        var isAdmin = User.IsInRole(RoleNames.Admin);
        if (!isAdmin)
        {
            // Protege campos reservados a Admin frente a overposting (API3:2023).
            model.MechanicId = repair.MechanicId;
            model.HourlyRate = repair.HourlyRate;
            ModelState.Remove(nameof(RepairFormViewModel.MechanicId));
            ModelState.Remove(nameof(RepairFormViewModel.HourlyRate));
        }
        else if (string.IsNullOrWhiteSpace(model.MechanicId))
        {
            ModelState.AddModelError(nameof(RepairFormViewModel.MechanicId), "Debes seleccionar un mecánico.");
        }
        else if (model.MechanicId != repair.MechanicId && !await IsMechanicAsync(model.MechanicId))
        {
            ModelState.AddModelError(nameof(RepairFormViewModel.MechanicId), InvalidMechanic);
        }

        if (!await context.Vehicles.AnyAsync(v => v.Id == model.VehicleId))
        {
            ModelState.AddModelError(nameof(RepairFormViewModel.VehicleId), "El vehículo seleccionado no existe.");
        }

        if (repair.IsClosed && !confirmClosed)
        {
            ModelState.AddModelError(string.Empty, ClosedRepairConfirmation.Required);
        }

        if (!ModelState.IsValid)
        {
            ViewBag.IsClosed = repair.IsClosed;
            model.Status = repair.Status;
            model.CompletedAt = repair.CompletedAt;
            await PopulateDropdownsAsync(model);
            return View("Form", model);
        }

        repair.VehicleId = model.VehicleId;
        repair.RepairType = model.RepairType;
        // Si la fecha no se ha tocado se conserva la guardada, con sus segundos y sin
        // ambigüedad en la hora que se repite al terminar el horario de verano.
        if (model.OpenedAt != ToFormTime(repair.OpenedAt))
        {
            repair.OpenedAt = model.OpenedAt.ToUniversalTime();
        }

        repair.MileageAtEntry = model.MileageAtEntry;
        repair.LaborHours = model.LaborHours;
        repair.Description = model.Description.Trim();

        if (isAdmin)
        {
            repair.MechanicId = model.MechanicId;
            repair.HourlyRate = model.HourlyRate;
        }

        await context.SaveChangesAsync();

        TempData["Message"] = "Reparación actualizada correctamente.";
        return RedirectToAction(nameof(Details), new { id = repair.Id });
    }

    /// <summary>Muestra la confirmación para eliminar una reparación (solo Admin).</summary>
    [HttpGet]
    [Authorize(Policy = PolicyNames.SoloAdmin)]
    public async Task<IActionResult> Delete(int id)
    {
        var repair = await context.Repairs
            .Include(r => r.Vehicle)
            .Include(r => r.Mechanic)
            .Include(r => r.RepairParts)
            .ThenInclude(rp => rp.SparePart)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (repair == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Delete);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        return View(repair);
    }

    /// <summary>Elimina la reparación (solo Admin). Las piezas vuelven al stock solo si no estaba cerrada.</summary>
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.SoloAdmin)]
    public async Task<IActionResult> DeleteConfirmed(int id, bool confirmClosed = false)
    {
        var repair = await context.Repairs
            .Include(r => r.RepairParts)
            .ThenInclude(rp => rp.SparePart)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (repair == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Delete);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        if (repair.IsClosed && !confirmClosed)
        {
            TempData["Error"] = ClosedRepairConfirmation.Required;
            return RedirectToAction(nameof(Delete), new { id });
        }


        var wasClosed = repair.IsClosed;
        if (!wasClosed)
        {
            foreach (var part in repair.RepairParts)
            {
                if (part.SparePart != null)
                {
                    part.SparePart.Stock += part.Quantity;
                }
            }
        }

        context.Repairs.Remove(repair);
        await context.SaveChangesAsync();

        TempData["Message"] = wasClosed
            ? "Reparación eliminada. Las piezas no se han devuelto al stock porque la reparación estaba cerrada."
            : "Reparación eliminada correctamente.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> Start(int id, string? returnUrl = null)
    {
        var repair = await context.Repairs.FirstOrDefaultAsync(r => r.Id == id);
        if (repair == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Update);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        if (!repair.Status.CanMoveTo(RepairStatus.InProgress))
        {
            TempData["Error"] = "Solo se puede iniciar una reparación pendiente o retomar una que espera recambios.";
            return RedirectBack(id, returnUrl);
        }

        repair.Status = RepairStatus.InProgress;
        await context.SaveChangesAsync();

        TempData["Message"] = "Reparación en progreso.";
        return RedirectBack(id, returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> WaitForParts(int id, string? returnUrl = null)
    {
        var repair = await context.Repairs.FirstOrDefaultAsync(r => r.Id == id);
        if (repair == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Update);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        if (!repair.Status.CanMoveTo(RepairStatus.WaitingParts))
        {
            TempData["Error"] = "Solo se puede esperar recambios en una reparación en progreso.";
            return RedirectBack(id, returnUrl);
        }

        repair.Status = RepairStatus.WaitingParts;
        await context.SaveChangesAsync();

        TempData["Message"] = "Reparación en espera de recambios.";
        return RedirectBack(id, returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> Complete(int id, string? returnUrl = null)
    {
        var repair = await context.Repairs
            .Include(r => r.RepairParts)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (repair == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.Update);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        if (!repair.Status.CanMoveTo(RepairStatus.Completed))
        {
            TempData["Error"] = "Solo se puede completar una reparación en progreso.";
            return RedirectBack(id, returnUrl);
        }

        if (repair.LaborHours <= 0)
        {
            TempData["Error"] = "Apunta las horas de mano de obra antes de completar la reparación.";
            return RedirectBack(id, returnUrl);
        }

        repair.Status = RepairStatus.Completed;
        repair.CompletedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();

        TempData["Message"] = $"Reparación completada. Coste total: {repair.TotalCost:N2} €.";
        return RedirectBack(id, returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.SoloAdmin)]
    public async Task<IActionResult> Deliver(int id, string? returnUrl = null)
    {
        var repair = await context.Repairs.FirstOrDefaultAsync(r => r.Id == id);
        if (repair == null)
        {
            return NotFound();
        }

        if (!repair.Status.CanMoveTo(RepairStatus.Delivered))
        {
            TempData["Error"] = "Solo se puede entregar una reparación completada.";
            return RedirectBack(id, returnUrl);
        }

        repair.Status = RepairStatus.Delivered;
        repair.DeliveredAt = DateTime.UtcNow;
        await context.SaveChangesAsync();

        TempData["Message"] = "Vehículo entregado al cliente. La reparación queda cerrada.";
        return RedirectBack(id, returnUrl);
    }

    /// <summary>
    /// Vuelve a la página desde la que se pulsó el botón, solo si es de esta aplicación;
    /// en cualquier otro caso, al detalle de la reparación.
    /// </summary>
    private IActionResult RedirectBack(int id, string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Details), new { id });

    /// <summary>Añade un recambio a la reparación autorizada y descuenta la cantidad del stock disponible.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> AddPart(int id, int sparePartId, int quantity, bool confirmClosed = false)
    {
        var repair = await context.Repairs
            .Include(r => r.RepairParts)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (repair == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, repair, WorkshopOperations.AddWork);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        if (repair.IsClosed && !confirmClosed)
        {
            TempData["Error"] = ClosedRepairConfirmation.Required;
            return RedirectToAction(nameof(Details), new { id });
        }

        if (sparePartId <= 0)
        {
            TempData["Error"] = "Debes seleccionar un recambio válido.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var sparePart = await context.SpareParts.FindAsync(sparePartId);
        if (sparePart == null)
        {
            return NotFound();
        }

        try
        {
            repair.AddPart(sparePart, quantity);
            await context.SaveChangesAsync();
            TempData["Message"] = "Pieza añadida correctamente.";
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or InvalidOperationException)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Quita una pieza asignada a la reparación autorizada y devuelve las unidades al stock.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> RemovePart(int id, int repairPartId, bool confirmClosed = false)
    {
        var repairPart = await context.RepairParts
            .Include(rp => rp.Repair)
            .Include(rp => rp.SparePart)
            .FirstOrDefaultAsync(rp => rp.Id == repairPartId && rp.RepairId == id);

        if (repairPart == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, repairPart.Repair, WorkshopOperations.AddWork);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        if (repairPart.Repair.IsClosed && !confirmClosed)
        {
            TempData["Error"] = ClosedRepairConfirmation.Required;
            return RedirectToAction(nameof(Details), new { id });
        }

        repairPart.SparePart.Stock += repairPart.Quantity;
        context.RepairParts.Remove(repairPart);
        await context.SaveChangesAsync();

        TempData["Message"] = "Pieza retirada de la reparación y stock restablecido.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
