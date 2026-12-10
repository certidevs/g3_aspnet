using G3AspNet.Authorization;
using G3AspNet.Data;
using G3AspNet.Models;
using G3AspNet.Services;
using G3AspNet.Utilities;
using G3AspNet.ViewModels.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace G3AspNet.Controllers;

/// <summary>Gestión de los vehículos del taller y consulta de su historial de reparaciones.</summary>
[Authorize]
public class VehicleController : Controller
{
    private readonly ApplicationDbContext context;
    private readonly UserManager<ApplicationUser> userManager;
    private readonly IAuthorizationService authorizationService;
    private readonly ImageStorage images;

    public VehicleController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IAuthorizationService authorizationService,
        ImageStorage images)
    {
        this.context = context;
        this.userManager = userManager;
        this.authorizationService = authorizationService;
        this.images = images;
    }

    /// <summary>
    /// Vehículos visibles en el listado: Admin y Mechanic ven todos;
    /// Customer y User solo ven los vehículos de su propiedad.
    /// </summary>
    private IQueryable<Vehicle> VisibleVehicles()
    {
        var vehicles = context.Vehicles.AsQueryable();

        if (User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Mechanic))
        {
            return vehicles;
        }

        var currentUserId = User.GetRequiredUserId();
        return vehicles.Where(vehicle => vehicle.OwnerId == currentUserId);
    }

    /// <summary>Lista los vehículos visibles para el usuario, incluyendo su propietario.</summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vehicles = await VisibleVehicles()
            .Include(vehicle => vehicle.Owner)
            .OrderBy(vehicle => vehicle.LicensePlate)
            .ToListAsync();

        return View(vehicles);
    }

    /// <summary>Muestra un vehículo con su propietario y su historial de reparaciones tras autorizar el recurso.</summary>
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        // Un mecánico solo ve en el historial las reparaciones que tiene asignadas.
        var onlyAssigned = !User.IsInRole(RoleNames.Admin) && User.IsInRole(RoleNames.Mechanic);
        var currentUserId = User.GetRequiredUserId();

        var vehicle = await context.Vehicles
            .Include(vehicle => vehicle.Owner)
            .Include(vehicle => vehicle.Repairs
                .Where(repair => !onlyAssigned || repair.MechanicId == currentUserId))
            .ThenInclude(repair => repair.Mechanic)
            .FirstOrDefaultAsync(vehicle => vehicle.Id == id);

        if (vehicle == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, vehicle, WorkshopOperations.Read);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        return View(vehicle);
    }

    /// <summary>Prepara la lista de clientes (rol Customer) para el desplegable de propietario.</summary>
    private async Task PopulateOwnersAsync(string? selectedOwnerId = null)
    {
        var customers = await userManager.GetUsersInRoleAsync(RoleNames.Customer);
        ViewBag.Owners = new SelectList(
            customers
                .OrderBy(customer => customer.DisplayName ?? customer.UserName)
                .Select(customer => new { customer.Id, Name = customer.DisplayName ?? customer.UserName }),
            "Id", "Name", selectedOwnerId);
    }

    /// <summary>Muestra el formulario vacío para dar de alta un vehículo.</summary>
    [HttpGet]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> Create()
    {
        await PopulateOwnersAsync();
        return View("Form", new VehicleFormViewModel { Year = DateTime.Now.Year });
    }

    /// <summary>Muestra el formulario relleno con los datos de un vehículo existente.</summary>
    [HttpGet]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> Edit(int id)
    {
        var vehicle = await context.Vehicles.FindAsync(id);
        if (vehicle == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, vehicle, WorkshopOperations.Update);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        await PopulateOwnersAsync(vehicle.OwnerId);
        return View("Form", new VehicleFormViewModel
        {
            Id = vehicle.Id,
            LicensePlate = vehicle.LicensePlate,
            VIN = vehicle.VIN,
            Brand = vehicle.Brand,
            Model = vehicle.Model,
            Year = vehicle.Year,
            FuelType = vehicle.FuelType,
            Mileage = vehicle.Mileage,
            OwnerId = vehicle.OwnerId,
            CurrentImageFileName = vehicle.ImageFileName
        });
    }

    /// <summary>Guarda el formulario mediante DTO anti-overposting: crea o actualiza el vehículo y su imagen opcional.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> Save(VehicleFormViewModel formModel)
    {
        Vehicle? existing = null;
        if (formModel.Id != 0)
        {
            existing = await context.Vehicles.FindAsync(formModel.Id);
            if (existing == null)
            {
                return NotFound();
            }

            var authResult = await authorizationService.AuthorizeAsync(User, existing, WorkshopOperations.Update);
            if (!authResult.Succeeded)
            {
                return Forbid();
            }

            formModel.CurrentImageFileName = existing.ImageFileName;
        }

        var licensePlate = formModel.LicensePlate?.Trim() ?? string.Empty;
        var plateInUse = await context.Vehicles
            .AnyAsync(other => other.LicensePlate.ToUpper() == licensePlate.ToUpper() && other.Id != formModel.Id);
        if (plateInUse)
        {
            ModelState.AddModelError(nameof(VehicleFormViewModel.LicensePlate), "Ya existe un vehículo con esa matrícula.");
        }

        // El desplegable solo ofrece clientes, pero un POST manipulado puede enviar el Id de cualquier cuenta.
        if (!string.IsNullOrEmpty(formModel.OwnerId))
        {
            var owner = await userManager.FindByIdAsync(formModel.OwnerId);
            if (owner is null || !await userManager.IsInRoleAsync(owner, RoleNames.Customer))
            {
                ModelState.AddModelError(nameof(VehicleFormViewModel.OwnerId), "El propietario debe ser un cliente existente.");
            }
        }

        if (!ModelState.IsValid)
        {
            await PopulateOwnersAsync(formModel.OwnerId);
            return View("Form", formModel);
        }

        string? newImageFileName = null;
        if (formModel.Image is not null)
        {
            var upload = images.Save(formModel.Image, ImageFolder.Vehicles);
            if (!upload.Succeeded)
            {
                ModelState.AddModelError(nameof(VehicleFormViewModel.Image), upload.Error!);
                await PopulateOwnersAsync(formModel.OwnerId);
                return View("Form", formModel);
            }

            newImageFileName = upload.FileName;
        }

        int savedId;
        if (existing is null)
        {
            var entity = new Vehicle
            {
                LicensePlate = licensePlate,
                VIN = formModel.VIN.Trim(),
                Brand = formModel.Brand.Trim(),
                Model = formModel.Model.Trim(),
                Year = formModel.Year,
                FuelType = formModel.FuelType,
                Mileage = formModel.Mileage,
                OwnerId = formModel.OwnerId,
                ImageFileName = newImageFileName
            };
            context.Vehicles.Add(entity);
            try
            {
                await context.SaveChangesAsync();
            }
            catch
            {
                images.Delete(newImageFileName, ImageFolder.Vehicles);
                throw;
            }

            savedId = entity.Id;
        }
        else
        {
            var oldImageFileName = existing.ImageFileName;
            existing.LicensePlate = licensePlate;
            existing.VIN = formModel.VIN.Trim();
            existing.Brand = formModel.Brand.Trim();
            existing.Model = formModel.Model.Trim();
            existing.Year = formModel.Year;
            existing.FuelType = formModel.FuelType;
            existing.Mileage = formModel.Mileage;
            existing.OwnerId = formModel.OwnerId;
            existing.ImageFileName = newImageFileName ?? (formModel.RemoveImage ? null : oldImageFileName);

            try
            {
                await context.SaveChangesAsync();
            }
            catch
            {
                images.Delete(newImageFileName, ImageFolder.Vehicles);
                throw;
            }

            if (!string.Equals(oldImageFileName, existing.ImageFileName, StringComparison.Ordinal))
            {
                images.Delete(oldImageFileName, ImageFolder.Vehicles);
            }

            savedId = existing.Id;
        }

        TempData["Message"] = "Vehículo guardado correctamente.";
        return RedirectToAction(nameof(Details), new { id = savedId });
    }

    /// <summary>Elimina un vehículo y su imagen, salvo que tenga reparaciones en su historial.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> Delete(int id)
    {
        var vehicle = await context.Vehicles.FindAsync(id);
        if (vehicle == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, vehicle, WorkshopOperations.Delete);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        var hasRepairs = await context.Repairs.AnyAsync(repair => repair.VehicleId == id);
        if (hasRepairs)
        {
            TempData["Error"] = "No se puede eliminar el vehículo: tiene reparaciones en su historial.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var imageFileName = vehicle.ImageFileName;
        context.Vehicles.Remove(vehicle);
        await context.SaveChangesAsync();
        images.Delete(imageFileName, ImageFolder.Vehicles);

        TempData["Message"] = "Vehículo eliminado correctamente.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Muestra la página de confirmación antes de eliminar un vehículo.</summary>
    [HttpGet]
    [Authorize(Policy = PolicyNames.GestionTaller)]
    public async Task<IActionResult> ConfirmDelete(int id)
    {
        var vehicle = await context.Vehicles.FindAsync(id);
        if (vehicle == null)
        {
            return NotFound();
        }

        var authResult = await authorizationService.AuthorizeAsync(User, vehicle, WorkshopOperations.Delete);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        return View("Delete", vehicle);
    }
}
