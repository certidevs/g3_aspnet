using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using G3AspNet.Models;
using G3AspNet.Models.Enum;

namespace G3AspNet.Data;

/// <summary>
/// Carga un conjunto realista de cuentas, vehículos, recambios y órdenes de trabajo pensado para
/// demostraciones en producción. Nunca expone contraseñas fijas en el código: exige configurar
/// <c>SeedData:Password</c> (por ejemplo, desde Secret Manager) y solo actúa si aún no existen
/// vehículos ni reparaciones en la base de datos.
/// </summary>
public static class ProductionDemoSeed
{
    private sealed record UserSpec(
        string UserName,
        string Email,
        string DisplayName,
        string? PhoneNumber,
        string Role,
        int CreatedDaysAgo);

    public static async Task SeedAsync(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        if (await context.Vehicles.AnyAsync() || await context.Repairs.AnyAsync())
        {
            logger.LogInformation("La base ya contiene datos del taller: se omite la carga demo de producción.");
            return;
        }

        var password = configuration["SeedData:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "SeedData:Profile=Production está habilitado, pero falta SeedData:Password. " +
                "Configura SeedData__Password (p. ej. en Secret Manager) y reinicia para sembrar los datos demo.");
            return;
        }

        var specs = new UserSpec[]
        {
            // Jefatura de taller y recepción
            new("carlos.mendoza", "carlos.mendoza@tallerg3.es", "Carlos Mendoza Ruiz", "+34 600 11 20 30", RoleNames.Admin, 420),

            // Equipo de mecánicos especialistas
            new("javier.molina", "javier.molina@tallerg3.es", "Javier Molina Serrano", "+34 600 21 34 50", RoleNames.Mechanic, 400),
            new("elena.navarro", "elena.navarro@tallerg3.es", "Elena Navarro Gil", "+34 600 22 45 61", RoleNames.Mechanic, 365),
            new("raul.ortega", "raul.ortega@tallerg3.es", "Raúl Ortega Cano", "+34 600 23 56 72", RoleNames.Mechanic, 310),
            new("sergio.blasco", "sergio.blasco@tallerg3.es", "Sergio Blasco Prieto", "+34 600 24 67 83", RoleNames.Mechanic, 240),

            // Cartera de clientes (Patricia sin teléfono para mostrar también el aviso por correo en entregas)
            new("laura.sanchez", "laura.sanchez@clientes-g3.es", "Laura Sánchez Gómez", "+34 600 41 18 92", RoleNames.Customer, 350),
            new("miguel.torres", "miguel.torres@clientes-g3.es", "Miguel Ángel Torres Vidal", "+34 600 42 29 03", RoleNames.Customer, 320),
            new("carmen.delgado", "carmen.delgado@clientes-g3.es", "Carmen Delgado Morales", "+34 600 43 30 14", RoleNames.Customer, 280),
            new("alejandro.romero", "alejandro.romero@clientes-g3.es", "Alejandro Romero Castro", "+34 600 44 51 25", RoleNames.Customer, 210),
            new("patricia.vega", "patricia.vega@clientes-g3.es", "Patricia Vega Herrera", null, RoleNames.Customer, 160),
            new("david.iglesias", "david.iglesias@clientes-g3.es", "David Iglesias Pardo", "+34 600 46 73 47", RoleNames.Customer, 95),

            // Cuenta recién registrada sin vehículos (muestra la portada de bienvenida y contacto del taller)
            new("andrea.castro", "andrea.castro@clientes-g3.es", "Andrea Castro Núñez", "+34 600 58 90 12", RoleNames.User, 2)
        };

        var users = new Dictionary<string, ApplicationUser>(StringComparer.OrdinalIgnoreCase);
        foreach (var spec in specs)
        {
            users[spec.UserName] = await EnsureProductionUserAsync(userManager, spec, password, logger);
        }

        var parts = await EnsureSparePartsAsync(context);
        var vehicles = await EnsureVehiclesAsync(context, users);
        await EnsureRepairsAsync(context, vehicles, parts, users);

        logger.LogInformation(
            "Datos demo de producción cargados: {Vehicles} vehículos, {Parts} recambios y {Repairs} reparaciones.",
            vehicles.Count,
            parts.Count,
            await context.Repairs.CountAsync());
    }

    /// <summary>
    /// Crea la cuenta demo si no existe. Nunca modifica ni asciende una cuenta previa que ya
    /// estuviera registrada con el mismo usuario o correo.
    /// </summary>
    private static async Task<ApplicationUser> EnsureProductionUserAsync(
        UserManager<ApplicationUser> userManager,
        UserSpec spec,
        string password,
        ILogger logger)
    {
        var existing = await userManager.FindByNameAsync(spec.UserName)
                       ?? await userManager.FindByEmailAsync(spec.Email);
        if (existing is not null)
        {
            if (await userManager.IsInRoleAsync(existing, spec.Role))
            {
                return existing;
            }

            logger.LogWarning(
                "Ya existe una cuenta con el usuario o correo de {UserName} con otro rol; no se modifica.",
                spec.UserName);
            throw new InvalidOperationException(
                $"Conflicto al cargar datos demo de producción: la cuenta '{spec.UserName}' ya existe con otro rol.");
        }

        var user = new ApplicationUser
        {
            UserName = spec.UserName,
            Email = spec.Email,
            DisplayName = spec.DisplayName,
            PhoneNumber = spec.PhoneNumber,
            PhoneNumberConfirmed = !string.IsNullOrWhiteSpace(spec.PhoneNumber),
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow.AddDays(-spec.CreatedDaysAgo)
        };

        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            // Las descripciones indican la regla de complejidad incumplida sin exponer la contraseña.
            throw new InvalidOperationException(
                $"No se pudo crear el usuario demo '{spec.UserName}': " +
                string.Join(" ", createResult.Errors.Select(error => error.Description)));
        }

        var roleResult = await userManager.AddToRoleAsync(user, spec.Role);
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            throw new InvalidOperationException($"No se pudo asignar el rol {spec.Role} a {spec.UserName}.");
        }

        return user;
    }

    private static async Task<Dictionary<string, SparePart>> EnsureSparePartsAsync(ApplicationDbContext context)
    {
        var catalog = new SparePart[]
        {
            new() { Reference = "CAS-EDGE5W30LL-5L", Name = "Aceite motor Castrol EDGE 5W-30 LL 5L", Brand = "Castrol", UnitPrice = 46.90m, Stock = 28, MinStock = 6 },
            new() { Reference = "MOT-8100XCLEAN-5L", Name = "Aceite motor Motul 8100 X-clean EFE 5W-30 5L", Brand = "Motul", UnitPrice = 49.50m, Stock = 18, MinStock = 5 },
            new() { Reference = "MAN-HU7020Z", Name = "Filtro de aceite cartucho HU 7020 z", Brand = "Mann-Filter", UnitPrice = 14.80m, Stock = 30, MinStock = 8 },
            new() { Reference = "BOS-F026407143", Name = "Filtro de aceite roscado P7143", Brand = "Bosch", UnitPrice = 13.20m, Stock = 24, MinStock = 6 },
            new() { Reference = "MAN-C27009", Name = "Filtro de aire admisión C 27 009", Brand = "Mann-Filter", UnitPrice = 21.40m, Stock = 20, MinStock = 5 },
            new() { Reference = "MAN-CUK26009", Name = "Filtro de habitáculo carbón activo CUK 26 009", Brand = "Mann-Filter", UnitPrice = 26.80m, Stock = 18, MinStock = 5 },
            new() { Reference = "BRE-P85126", Name = "Juego pastillas de freno delanteras P 85 126", Brand = "Brembo", UnitPrice = 64.50m, Stock = 12, MinStock = 4 },
            new() { Reference = "BRE-09B97211", Name = "Pareja discos de freno ventilados 312 mm", Brand = "Brembo", UnitPrice = 138.00m, Stock = 4, MinStock = 3 },
            new() { Reference = "ATE-SL6-DOT4-1L", Name = "Líquido de frenos DOT 4 SL.6 ESP 1L", Brand = "ATE", UnitPrice = 15.90m, Stock = 16, MinStock = 4 },
            new() { Reference = "NGK-95770-ILZKBR7B8G", Name = "Bujía de encendido láser iridio", Brand = "NGK", UnitPrice = 16.50m, Stock = 24, MinStock = 8 },
            new() { Reference = "MIC-PS5-2254517", Name = "Neumático Pilot Sport 5 225/45 ZR17 94Y", Brand = "Michelin", UnitPrice = 124.00m, Stock = 16, MinStock = 4 },
            new() { Reference = "CON-EC6-2055516", Name = "Neumático EcoContact 6 205/55 R16 91V", Brand = "Continental", UnitPrice = 96.50m, Stock = 10, MinStock = 4 },
            new() { Reference = "GAT-KP15678XS", Name = "Kit distribución + bomba de agua PowerGrip", Brand = "Gates", UnitPrice = 189.00m, Stock = 3, MinStock = 2 },
            new() { Reference = "VAR-599315-AGM70", Name = "Batería AGM Start-Stop 12V 70Ah 760A", Brand = "Varta", UnitPrice = 172.00m, Stock = 8, MinStock = 3 },
            new() { Reference = "BOS-3397007863", Name = "Juego escobillas limpiaparabrisas Aerotwin A863S", Brand = "Bosch", UnitPrice = 31.50m, Stock = 15, MinStock = 4 },
            new() { Reference = "OSR-64210NB200", Name = "Lámpara halógena H7 Night Breaker 200 12V", Brand = "Osram", UnitPrice = 18.90m, Stock = 14, MinStock = 4 },
            new() { Reference = "VAL-046891", Name = "Piloto trasero izquierdo LED completo", Brand = "Valeo", UnitPrice = 145.00m, Stock = 3, MinStock = 2 },
            new() { Reference = "PPG-DELTRON-KIT1L", Name = "Kit aparejo y barniz acrílico HS cabina 1L", Brand = "PPG", UnitPrice = 68.00m, Stock = 9, MinStock = 3 }
        };

        var existingRefs = (await context.SpareParts
            .Select(part => part.Reference)
            .ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = catalog.Where(part => !existingRefs.Contains(part.Reference)).ToList();
        if (missing.Count > 0)
        {
            await context.SpareParts.AddRangeAsync(missing);
            await context.SaveChangesAsync();
        }

        return (await context.SpareParts.ToListAsync())
            .ToDictionary(part => part.Reference, StringComparer.OrdinalIgnoreCase);
    }

    private static async Task<Dictionary<string, Vehicle>> EnsureVehiclesAsync(
        ApplicationDbContext context,
        IReadOnlyDictionary<string, ApplicationUser> users)
    {
        // Matrículas españolas DGT vigentes (sin vocales ni Ñ/Q, serie acorde al año) y VIN ISO 3779 (17 caracteres sin I, O, Q).
        var fleet = new Vehicle[]
        {
            new() { LicensePlate = "4821KRT", VIN = "VSSZZZ5FZKR048219", Brand = "SEAT", Model = "León 2.0 TDI 150 CV", Year = 2018, FuelType = FuelType.Diesel, Mileage = 128450, OwnerId = users["laura.sanchez"].Id },
            new() { LicensePlate = "7390LWD", VIN = "JTDKBABB40A073904", Brand = "Toyota", Model = "Corolla 1.8 Hybrid", Year = 2022, FuelType = FuelType.Hybrid, Mileage = 41200, OwnerId = users["laura.sanchez"].Id },
            new() { LicensePlate = "2165JHN", VIN = "VF1R9800754216508", Brand = "Renault", Model = "Kangoo 1.5 Blue dCi", Year = 2016, FuelType = FuelType.Diesel, Mileage = 186900, OwnerId = users["miguel.torres"].Id },
            new() { LicensePlate = "8542LBG", VIN = "WVWZZZCDZMW085421", Brand = "Volkswagen", Model = "Golf 1.5 eTSI", Year = 2020, FuelType = FuelType.Petrol, Mileage = 74600, OwnerId = users["miguel.torres"].Id },
            new() { LicensePlate = "3917MJP", VIN = "TMBLJ7NS4P8039172", Brand = "Škoda", Model = "Octavia Combi 2.0 TDI", Year = 2023, FuelType = FuelType.Diesel, Mileage = 36800, OwnerId = users["miguel.torres"].Id },
            new() { LicensePlate = "6048KZV", VIN = "VR3USHNSKKJ604815", Brand = "Peugeot", Model = "2008 1.2 PureTech", Year = 2019, FuelType = FuelType.Petrol, Mileage = 93150, OwnerId = users["carmen.delgado"].Id },
            new() { LicensePlate = "9183MTR", VIN = "5YJ3E1EA8PF918306", Brand = "Tesla", Model = "Model 3 Long Range", Year = 2024, FuelType = FuelType.Electric, Mileage = 19400, OwnerId = users["carmen.delgado"].Id },
            new() { LicensePlate = "1574LKP", VIN = "UU1DJF00865157439", Brand = "Dacia", Model = "Duster 1.0 ECO-G", Year = 2021, FuelType = FuelType.LPG, Mileage = 68300, OwnerId = users["alejandro.romero"].Id },
            new() { LicensePlate = "5209HVX", VIN = "WBA3D31050F520941", Brand = "BMW", Model = "320d Touring", Year = 2014, FuelType = FuelType.Diesel, Mileage = 214700, OwnerId = users["alejandro.romero"].Id },
            new() { LicensePlate = "3680LZN", VIN = "TMAJ381ADMJ368027", Brand = "Hyundai", Model = "Tucson 1.6 TGDI HEV", Year = 2022, FuelType = FuelType.Hybrid, Mileage = 52900, OwnerId = users["patricia.vega"].Id },
            new() { LicensePlate = "7924KDF", VIN = "WF0FXXWPMFHK79246", Brand = "Ford", Model = "Focus 1.0 EcoBoost", Year = 2017, FuelType = FuelType.Petrol, Mileage = 119500, OwnerId = users["patricia.vega"].Id },
            new() { LicensePlate = "8416MCB", VIN = "VSSZZZKMZNR084163", Brand = "CUPRA", Model = "Formentor 1.5 TSI", Year = 2023, FuelType = FuelType.Petrol, Mileage = 29750, OwnerId = users["david.iglesias"].Id },
            new() { LicensePlate = "2753MXZ", VIN = "KMHK381CPPU275318", Brand = "Kia", Model = "Niro EV 64.8 kWh", Year = 2024, FuelType = FuelType.Electric, Mileage = 14200, OwnerId = users["david.iglesias"].Id }
        };

        await context.Vehicles.AddRangeAsync(fleet);
        await context.SaveChangesAsync();

        return (await context.Vehicles.ToListAsync())
            .ToDictionary(vehicle => vehicle.LicensePlate, StringComparer.OrdinalIgnoreCase);
    }

    private static async Task EnsureRepairsAsync(
        ApplicationDbContext context,
        IReadOnlyDictionary<string, Vehicle> vehicles,
        IReadOnlyDictionary<string, SparePart> parts,
        IReadOnlyDictionary<string, ApplicationUser> users)
    {
        var javier = users["javier.molina"];
        var elena = users["elena.navarro"];
        var raul = users["raul.ortega"];
        var sergio = users["sergio.blasco"];

        var repairs = new List<Repair>();

        // --- 1. HISTORIAL ENTREGADO (12 reparaciones cerradas y facturadas, con precios históricos) ---

        var r1 = NewRepair(vehicles["4821KRT"], javier, RepairType.OilChange, RepairStatus.Delivered,
            "Mantenimiento periódico 115.000 km: aceite sintético LongLife y filtros de aceite y aire", 210, 209, 114800, 1.5m, 46m);
        r1.AddPart(parts["CAS-EDGE5W30LL-5L"], 1, 44.50m);
        r1.AddPart(parts["MAN-HU7020Z"], 1, 13.90m);
        r1.AddPart(parts["MAN-C27009"], 1, 19.90m);
        repairs.Add(r1);

        var r2 = NewRepair(vehicles["2165JHN"], raul, RepairType.Other, RepairStatus.Delivered,
            "Sustitución preventiva de correa de distribución y bomba de agua a los 170.000 km", 185, 183, 171200, 4.5m, 48m);
        r2.AddPart(parts["GAT-KP15678XS"], 1, 182.00m);
        repairs.Add(r2);

        var r3 = NewRepair(vehicles["8542LBG"], javier, RepairType.GeneralInspection, RepairStatus.Delivered,
            "Revisión oficial de los 60.000 km, sustitución de 4 bujías de iridio y filtro de habitáculo", 150, 149, 61400, 2.5m, 48m);
        r3.AddPart(parts["MOT-8100XCLEAN-5L"], 1, 47.90m);
        r3.AddPart(parts["MAN-HU7020Z"], 1, 14.20m);
        r3.AddPart(parts["NGK-95770-ILZKBR7B8G"], 4, 15.80m);
        r3.AddPart(parts["MAN-CUK26009"], 1, 25.50m);
        repairs.Add(r3);

        var r4 = NewRepair(vehicles["6048KZV"], elena, RepairType.Tires, RepairStatus.Delivered,
            "Montaje, equilibrado y paralelo de cuatro neumáticos Continental 205/55 R16", 132, 131, 82900, 2.0m, 46m);
        r4.AddPart(parts["CON-EC6-2055516"], 4, 93.00m);
        repairs.Add(r4);

        var r5 = NewRepair(vehicles["5209HVX"], raul, RepairType.Other, RepairStatus.Delivered,
            "Renovación completa de frenos delanteros: discos ventilados, pastillas Brembo y purgado DOT 4", 110, 109, 199800, 2.5m, 50m);
        r5.AddPart(parts["BRE-09B97211"], 1, 132.00m);
        r5.AddPart(parts["BRE-P85126"], 1, 61.90m);
        r5.AddPart(parts["ATE-SL6-DOT4-1L"], 1, 14.90m);
        repairs.Add(r5);

        var r6 = NewRepair(vehicles["7390LWD"], elena, RepairType.OilChange, RepairStatus.Delivered,
            "Mantenimiento anual sistema híbrido, cambio de aceite y filtro de habitáculo", 92, 91, 29400, 1.5m, 48m);
        r6.AddPart(parts["MOT-8100XCLEAN-5L"], 1, 48.50m);
        r6.AddPart(parts["BOS-F026407143"], 1, 12.80m);
        r6.AddPart(parts["MAN-CUK26009"], 1, 25.90m);
        repairs.Add(r6);

        var r7 = NewRepair(vehicles["1574LKP"], javier, RepairType.GeneralInspection, RepairStatus.Delivered,
            "Inspección pre-ITV, reglaje de faros, sustitución de lámparas H7 y escobillas delanteras", 74, 74, 59100, 1.25m, 46m);
        r7.AddPart(parts["OSR-64210NB200"], 2, 17.90m);
        r7.AddPart(parts["BOS-3397007863"], 1, 29.90m);
        repairs.Add(r7);

        var r8 = NewRepair(vehicles["3680LZN"], elena, RepairType.OilChange, RepairStatus.Delivered,
            "Revisión de los 45.000 km con cambio de aceite, filtro de aceite y filtro de aire", 58, 57, 45100, 1.75m, 48m);
        r8.AddPart(parts["CAS-EDGE5W30LL-5L"], 1, 45.90m);
        r8.AddPart(parts["BOS-F026407143"], 1, 13.00m);
        r8.AddPart(parts["MAN-C27009"], 1, 20.50m);
        repairs.Add(r8);

        var r9 = NewRepair(vehicles["3917MJP"], javier, RepairType.OilChange, RepairStatus.Delivered,
            "Primera revisión de mantenimiento 30.000 km según plan del fabricante", 42, 41, 30200, 1.5m, 48m);
        r9.AddPart(parts["CAS-EDGE5W30LL-5L"], 1, 46.90m);
        r9.AddPart(parts["MAN-HU7020Z"], 1, 14.80m);
        repairs.Add(r9);

        var r10 = NewRepair(vehicles["8416MCB"], elena, RepairType.Tires, RepairStatus.Delivered,
            "Sustitución de los cuatro neumáticos por Michelin Pilot Sport 5 y alineación 3D", 28, 27, 26900, 2.0m, 50m);
        r10.AddPart(parts["MIC-PS5-2254517"], 4, 121.00m);
        repairs.Add(r10);

        var r11 = NewRepair(vehicles["9183MTR"], elena, RepairType.BrakeFluidChange, RepairStatus.Delivered,
            "Comprobación de circuito de frenos regenerativo, renovación DOT 4 SL.6 y filtro HEPA habitáculo", 19, 18, 17800, 1.5m, 52m);
        r11.AddPart(parts["ATE-SL6-DOT4-1L"], 2, 15.90m);
        r11.AddPart(parts["MAN-CUK26009"], 1, 26.80m);
        repairs.Add(r11);

        var r12 = NewRepair(vehicles["7924KDF"], sergio, RepairType.Bodywork, RepairStatus.Delivered,
            "Sustitución de piloto trasero izquierdo roto en aparcamiento y ajuste de paragolpes", 35, 33, 116200, 2.0m, 48m);
        r12.AddPart(parts["VAL-046891"], 1, 142.00m);
        repairs.Add(r12);

        // --- 2. LISTAS PARA ENTREGAR (3 reparaciones terminadas esperando recogida del cliente) ---

        // Laura tiene teléfono (+34 600...): muestra botón directo de llamada.
        var r13 = NewRepair(vehicles["4821KRT"], raul, RepairType.Other, RepairStatus.Completed,
            "Sustitución de discos y pastillas de freno delanteras y purgado del circuito hidráulico", 4, 2, 128400, 2.25m, 48m);
        r13.AddPart(parts["BRE-09B97211"], 1);
        r13.AddPart(parts["BRE-P85126"], 1);
        r13.AddPart(parts["ATE-SL6-DOT4-1L"], 1);
        repairs.Add(r13);

        // Patricia no tiene teléfono registrado: muestra botón de aviso por correo electrónico.
        var r14 = NewRepair(vehicles["3680LZN"], javier, RepairType.GeneralInspection, RepairStatus.Completed,
            "Diagnosis de fallo de arranque en frío y sustitución de batería auxiliar AGM Start-Stop", 3, 1, 52850, 1.25m, 48m);
        r14.AddPart(parts["VAR-599315-AGM70"], 1);
        repairs.Add(r14);

        // Miguel tiene teléfono: furgoneta de reparto lista desde ayer.
        var r15 = NewRepair(vehicles["2165JHN"], elena, RepairType.Tires, RepairStatus.Completed,
            "Sustitución de pareja de neumáticos delanteros por desgaste y equilibrado", 2, 1, 186850, 1.25m, 46m);
        r15.AddPart(parts["CON-EC6-2055516"], 2);
        repairs.Add(r15);

        // --- 3. EN EL TALLER AHORA (9 reparaciones abiertas en distintos estados y mecánicos) ---

        // Con retraso (> 5 días abierta) + agota el stock del kit de distribución (Stock pasa a 0).
        var r16 = NewRepair(vehicles["6048KZV"], raul, RepairType.Other, RepairStatus.WaitingParts,
            "Sustitución de kit de distribución completo; pendiente de recibir retenes de árbol de levas", 8, null, 93150, 3.5m, 48m);
        r16.AddPart(parts["GAT-KP15678XS"], 2);
        repairs.Add(r16);

        // Con retraso (> 5 días abierta) en cabina de carrocería y deja el piloto LED en stock bajo (1 ud).
        var r17 = NewRepair(vehicles["5209HVX"], sergio, RepairType.Bodywork, RepairStatus.InProgress,
            "Reparación de golpe trasero izquierdo en bancada, sustitución de piloto LED y cuadre de portón", 7, null, 214700, 6.5m, 52m);
        r17.AddPart(parts["VAL-046891"], 1);
        repairs.Add(r17);

        // Vehículo con DOS reparaciones abiertas a la vez (7924KDF: carrocería en curso + pintura pendiente -> badge «2 abiertas»).
        var r18 = NewRepair(vehicles["7924KDF"], sergio, RepairType.Bodywork, RepairStatus.InProgress,
            "Desabollado y preparación de puerta delantera y aleta derecha por roce en garaje", 3, null, 119500, 4.0m, 50m);
        repairs.Add(r18);

        var r19 = NewRepair(vehicles["7924KDF"], sergio, RepairType.Painting, RepairStatus.Pending,
            "Igualación de color bicapa y lacado en cabina de lateral derecho completo", 2, null, 119500, 0m, 50m);
        r19.AddPart(parts["PPG-DELTRON-KIT1L"], 1);
        repairs.Add(r19);

        // En progreso recién empezada sin horas apuntadas todavía (muestra «Apuntar horas» al mecánico Javier).
        var r20 = NewRepair(vehicles["8542LBG"], javier, RepairType.OilChange, RepairStatus.InProgress,
            "Servicio de mantenimiento de 75.000 km con cambio de aceite 5W-30 y todos los filtros", 1, null, 74600, 0m, 48m);
        r20.AddPart(parts["CAS-EDGE5W30LL-5L"], 1);
        r20.AddPart(parts["MAN-HU7020Z"], 1);
        r20.AddPart(parts["MAN-C27009"], 1);
        repairs.Add(r20);

        // Esperando recambios: deja discos ventilados Brembo en stock bajo (1 ud <= mín. 3).
        var r21 = NewRepair(vehicles["8416MCB"], raul, RepairType.BrakeFluidChange, RepairStatus.WaitingParts,
            "Mejora de frenada delantera y líquido DOT 4; a la espera de latiguillos metálicos", 2, null, 29750, 1.5m, 50m);
        r21.AddPart(parts["BRE-09B97211"], 1);
        r21.AddPart(parts["BRE-P85126"], 1);
        r21.AddPart(parts["ATE-SL6-DOT4-1L"], 1);
        repairs.Add(r21);

        // En progreso con Elena: deja neumáticos Continental en stock bajo (2 uds <= mín. 4).
        var r22 = NewRepair(vehicles["1574LKP"], elena, RepairType.Tires, RepairStatus.InProgress,
            "Sustitución de dos neumáticos traseros, válvulas nuevas y revisión de estanqueidad GLP", 1, null, 68300, 1.5m, 48m);
        r22.AddPart(parts["CON-EC6-2055516"], 2);
        repairs.Add(r22);

        // Pendientes de empezar hoy para Javier y Elena (activan la tarjeta «Siguiente trabajo»).
        repairs.Add(NewRepair(vehicles["7390LWD"], javier, RepairType.GeneralInspection, RepairStatus.Pending,
            "Revisión de los 40.000 km y chequeo preventivo antes de viaje largo", 1, null, 41200, 0m, 48m));

        repairs.Add(NewRepair(vehicles["2753MXZ"], elena, RepairType.GeneralInspection, RepairStatus.Pending,
            "Primera revisión anual de vehículo eléctrico, diagnóstico SOH de batería y filtro de habitáculo", 0, null, 14200, 0m, 52m));

        context.Repairs.AddRange(repairs);
        await context.SaveChangesAsync();
    }

    private static Repair NewRepair(
        Vehicle vehicle,
        ApplicationUser mechanic,
        RepairType type,
        RepairStatus status,
        string description,
        int openedDaysAgo,
        int? completedDaysAgo,
        int mileageAtEntry,
        decimal laborHours,
        decimal hourlyRate)
    {
        var now = DateTime.UtcNow;
        var openedAt = now.AddDays(-openedDaysAgo).AddHours(-3);
        var completedAt = completedDaysAgo is null
            ? (DateTime?)null
            : now.AddDays(-completedDaysAgo.Value).AddHours(-1);

        DateTime? deliveredAt = null;
        if (status == RepairStatus.Delivered && completedAt is { } completed)
        {
            var nextDay = completed.AddHours(6);
            deliveredAt = nextDay > now ? now : nextDay;
        }

        return new Repair
        {
            VehicleId = vehicle.Id,
            MechanicId = mechanic.Id,
            RepairType = type,
            Status = status,
            Description = description,
            OpenedAt = openedAt,
            CompletedAt = completedAt,
            DeliveredAt = deliveredAt,
            MileageAtEntry = mileageAtEntry,
            LaborHours = laborHours,
            HourlyRate = hourlyRate
        };
    }
}
