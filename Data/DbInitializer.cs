using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using G3AspNet.Models;
using G3AspNet.Models.Enum;

namespace G3AspNet.Data;

/// <summary>
/// Prepara la base de datos al arrancar: esquema, roles, administrador inicial y, si se pide,
/// cuentas y datos demo.
/// </summary>
public static class DbInitializer
{
    /// <summary>
    /// Producción (PostgreSQL) aplica las migraciones de <c>Migrations/</c>. SQLite (desarrollo y pruebas)
    /// no usa migraciones: crea el esquema con <c>EnsureCreated</c> y se recrea cuando cambia el modelo.
    /// </summary>
    private static async Task PrepareSchemaAsync(ApplicationDbContext context, ILogger logger)
    {
        if (!context.Database.IsNpgsql())
        {
            await context.Database.EnsureCreatedAsync();
            return;
        }

        // Cloud Run puede arrancar varias instancias a la vez: EF Core toma un bloqueo en la base
        // mientras migra, así que solo una aplica los cambios y las demás esperan.
        if (await context.Database.CanConnectAsync())
        {
            await BaselineLegacyDatabaseAsync(context, logger);
        }

        // Si la base no existe, Migrate la crea.
        await context.Database.MigrateAsync();
    }

    /// <summary>
    /// Las bases de producción anteriores a las migraciones se crearon con <c>EnsureCreated</c>: tienen
    /// las tablas pero no el historial de migraciones. Se deja la base al día y se registra la migración
    /// inicial como aplicada para que <c>Migrate</c> no intente crear las tablas otra vez.
    /// </summary>
    private static async Task BaselineLegacyDatabaseAsync(ApplicationDbContext context, ILogger logger)
    {
        const string initialMigration = "20261201195157_InitialCreate";

        if ((await context.Database.GetAppliedMigrationsAsync()).Any()
            || !await TableExistsAsync(context, "AspNetUsers"))
        {
            return;
        }

        logger.LogWarning("Base de datos sin historial de migraciones: se registra {Migration} como aplicada.", initialMigration);

        // Única diferencia conocida entre las bases antiguas y la migración inicial.
        await context.Database.ExecuteSqlRawAsync(
            "ALTER TABLE \"Repairs\" ADD COLUMN IF NOT EXISTS \"DeliveredAt\" timestamp with time zone NULL");

        await context.Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\" (\"MigrationId\" character varying(150) NOT NULL, \"ProductVersion\" character varying(32) NOT NULL, CONSTRAINT \"PK___EFMigrationsHistory\" PRIMARY KEY (\"MigrationId\"))");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ({0}, {1}) ON CONFLICT DO NOTHING",
            initialMigration, "10.0.11");
    }

    private static async Task<bool> TableExistsAsync(ApplicationDbContext context, string table)
    {
        var connection = context.Database.GetDbConnection();
        var wasClosed = connection.State != System.Data.ConnectionState.Open;
        if (wasClosed)
        {
            await connection.OpenAsync();
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = current_schema() AND table_name = @table)";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "table";
            parameter.Value = table;
            command.Parameters.Add(parameter);
            return (bool)(await command.ExecuteScalarAsync())!;
        }
        finally
        {
            if (wasClosed)
            {
                await connection.CloseAsync();
            }
        }
    }

    public static async Task InitializeAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var configuration = services.GetRequiredService<IConfiguration>();

        // Borrar la base solo tiene sentido en desarrollo (como create-drop con H2 en Spring).
        // Por defecto se conservan los datos.
        if (configuration.GetValue("Database:RecreateOnStartup", false))
        {
            await context.Database.EnsureDeletedAsync();
        }

        await PrepareSchemaAsync(context, services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DbInitializer)));

        // Los datos demo solo se cargan en una base sin cuentas: nunca se mezclan con datos reales
        // ni asignan roles a cuentas que alguien haya registrado con el mismo nombre.
        var isNewDatabase = !await context.Users.AnyAsync();

        // Los roles son necesarios siempre: el registro asigna el rol User.
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        await EnsureRoleAsync(roleManager, RoleNames.User);
        await EnsureRoleAsync(roleManager, RoleNames.Admin);
        await EnsureRoleAsync(roleManager, RoleNames.Customer);
        await EnsureRoleAsync(roleManager, RoleNames.Mechanic);

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DbInitializer));
        await EnsureInitialAdminAsync(userManager, configuration, logger);

        if (!configuration.GetValue("SeedData:Enabled", false))
        {
            await WarnIfThereIsNoAdminAsync(userManager, logger);
            return;
        }

        var profile = configuration.GetValue("SeedData:Profile", "Development")!;
        if (profile.Equals("Production", StringComparison.OrdinalIgnoreCase))
        {
            await ProductionDemoSeed.SeedAsync(context, userManager, configuration, logger);
            await DemoVehiclePhotos.AssignAsync(context);
            await WarnIfThereIsNoAdminAsync(userManager, logger);
            return;
        }

        if (!isNewDatabase)
        {
            logger.LogInformation("La base ya tiene cuentas: no se cargan los datos demo.");
            await DemoVehiclePhotos.AssignAsync(context);
            return;
        }

        await EnsureUserAsync(
            userManager,
            username: "admin",
            email: "admin@g3.local",
            displayName: "Administrador",
            password: "Admin123!",
            role: RoleNames.Admin);

        await EnsureUserAsync(
            userManager,
            username: "user",
            email: "user@g3.local",
            displayName: "Usuario de demo",
            password: "User123!",
            role: RoleNames.User);

        await EnsureUserAsync(
            userManager,
            username: "customer",
            email: "customer@g3.local",
            displayName: "Cliente Demo",
            password: "Customer123!",
            role: RoleNames.Customer);

        await EnsureUserAsync(
            userManager,
            username: "mechanic",
            email: "mechanic@g3.local",
            displayName: "Mecánico Demo",
            password: "Mechanic123!",
            role: RoleNames.Mechanic);

        // Más clientes y mecánicos para que los vehículos y las reparaciones tengan varios dueños y mecánicos.
        await EnsureUserAsync(
            userManager,
            username: "customer2",
            email: "customer2@g3.local",
            displayName: "Lucía Fernández",
            password: "Customer123!",
            role: RoleNames.Customer);

        await EnsureUserAsync(
            userManager,
            username: "customer3",
            email: "customer3@g3.local",
            displayName: "Marcos Ruiz",
            password: "Customer123!",
            role: RoleNames.Customer);

        await EnsureUserAsync(
            userManager,
            username: "mechanic2",
            email: "mechanic2@g3.local",
            displayName: "Raúl Ortega",
            password: "Mechanic123!",
            role: RoleNames.Mechanic);

        await EnsureUserAsync(
            userManager,
            username: "mechanic3",
            email: "mechanic3@g3.local",
            displayName: "Elena Navarro",
            password: "Mechanic123!",
            role: RoleNames.Mechanic);

        // Orden obligatorio: los vehículos y los recambios van antes que las reparaciones que los usan.
        await EnsureVehiclesAsync(context, userManager);
        await EnsureSparePartsAsync(context);
        await EnsureRepairsAsync(context, userManager);
        await DemoVehiclePhotos.AssignAsync(context);
    }

    private static async Task EnsureRoleAsync(RoleManager<IdentityRole> roleManager, string roleName)
    {
        if (!await roleManager.RoleExistsAsync(roleName))
        {
            var result = await roleManager.CreateAsync(new IdentityRole(roleName));
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"No se pudo crear el rol {roleName}.");
            }
        }
    }

    /// <summary>
    /// Crea el primer administrador con los datos de la sección <c>AdminAccount</c>. Solo actúa
    /// mientras no exista ningún administrador: nunca cambia una cuenta ya creada.
    /// </summary>
    private static async Task EnsureInitialAdminAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        var username = configuration["AdminAccount:UserName"]?.Trim();
        var email = configuration["AdminAccount:Email"]?.Trim();
        var password = configuration["AdminAccount:Password"];

        if (string.IsNullOrEmpty(username) && string.IsNullOrEmpty(email) && string.IsNullOrEmpty(password))
        {
            return;
        }

        if ((await userManager.GetUsersInRoleAsync(RoleNames.Admin)).Count > 0)
        {
            return;
        }

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            throw new InvalidOperationException(
                "Para crear el administrador inicial hacen falta AdminAccount:UserName, " +
                "AdminAccount:Email y AdminAccount:Password.");
        }

        // No se asciende una cuenta existente: podría haberla registrado cualquiera.
        if (await userManager.FindByNameAsync(username) is not null ||
            await userManager.FindByEmailAsync(email) is not null)
        {
            logger.LogError(
                "No se ha creado el administrador inicial: ya existe una cuenta con ese usuario o email. " +
                "Configura otros valores en AdminAccount.");
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = username,
            Email = email,
            DisplayName = "Administrador",
            EmailConfirmed = true,
            IsActive = true
        };

        var createResult = await userManager.CreateAsync(admin, password);
        if (!createResult.Succeeded)
        {
            // Las descripciones de Identity explican la regla incumplida; no contienen la contraseña.
            throw new InvalidOperationException(
                "No se pudo crear el administrador inicial: " +
                string.Join(" ", createResult.Errors.Select(error => error.Description)));
        }

        var roleResult = await userManager.AddToRoleAsync(admin, RoleNames.Admin);
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(admin);
            throw new InvalidOperationException("No se pudo asignar el rol Admin al administrador inicial.");
        }

        logger.LogInformation("Administrador inicial creado: {UserId}.", admin.Id);
    }

    private static async Task WarnIfThereIsNoAdminAsync(
        UserManager<ApplicationUser> userManager,
        ILogger logger)
    {
        if ((await userManager.GetUsersInRoleAsync(RoleNames.Admin)).Count == 0)
        {
            logger.LogWarning(
                "No hay ningún administrador. Define AdminAccount:UserName, AdminAccount:Email y " +
                "AdminAccount:Password y reinicia la aplicación.");
        }
    }

    private static async Task EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string username,
        string email,
        string displayName,
        string password,
        string role)
    {
        var user = await userManager.FindByNameAsync(username);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = username,
                Email = email,
                DisplayName = displayName,
                EmailConfirmed = true,
                IsActive = true
            };
            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException($"No se pudo crear el usuario demo {username}.");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            var roleResult = await userManager.AddToRoleAsync(user, role);
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException($"No se pudo asignar el rol {role} a {username}.");
            }
        }
    }

    private static async Task EnsureVehiclesAsync(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        if (await context.Vehicles.AnyAsync())
        {
            return;
        }

        var customerUser = await userManager.FindByNameAsync("customer")
                           ?? (await userManager.GetUsersInRoleAsync(RoleNames.Customer)).FirstOrDefault();
        var customer2 = await userManager.FindByNameAsync("customer2");
        var customer3 = await userManager.FindByNameAsync("customer3");

        if (customerUser is null || customer2 is null || customer3 is null)
        {
            return;
        }

        var demoVehicles = new List<Vehicle>
        {
            new Vehicle
            {
                LicensePlate = "1234ABC",
                VIN = "VF1BB050F12345678",
                Brand = "Renault",
                Model = "Clio 1.5 dCi",
                Year = 2018,
                FuelType = FuelType.Diesel,
                Mileage = 87500,
                OwnerId = customerUser.Id
            },
            new Vehicle
            {
                LicensePlate = "5678DEF",
                VIN = "WVWZZZ3CZWE098765",
                Brand = "Volkswagen",
                Model = "Golf 1.5 TSI",
                Year = 2021,
                FuelType = FuelType.Petrol,
                Mileage = 42300,
                OwnerId = customerUser.Id
            },
            new Vehicle
            {
                LicensePlate = "9012GHI",
                VIN = "JTDKN36U001234567",
                Brand = "Toyota",
                Model = "Yaris Hybrid",
                Year = 2023,
                FuelType = FuelType.Hybrid,
                Mileage = 15800,
                OwnerId = customerUser.Id
            },
            new Vehicle
            {
                LicensePlate = "3456JKL",
                VIN = "VSSZZZ5FZKR123456",
                Brand = "Seat",
                Model = "León 2.0 TDI",
                Year = 2019,
                FuelType = FuelType.Diesel,
                Mileage = 112400,
                OwnerId = customer2.Id
            },
            new Vehicle
            {
                LicensePlate = "7890MNP",
                VIN = "WF0FXXWPMFGA12345",
                Brand = "Ford",
                Model = "Focus 1.0 EcoBoost",
                Year = 2016,
                FuelType = FuelType.Petrol,
                Mileage = 134000,
                OwnerId = customer2.Id
            },
            new Vehicle
            {
                LicensePlate = "2468RST",
                VIN = "5YJ3E1EA7NF123456",
                Brand = "Tesla",
                Model = "Model 3",
                Year = 2022,
                FuelType = FuelType.Electric,
                Mileage = 38900,
                OwnerId = customer3.Id
            },
            new Vehicle
            {
                LicensePlate = "1357VWX",
                VIN = "UU1DJF00XL1234567",
                Brand = "Dacia",
                Model = "Sandero GLP",
                Year = 2020,
                FuelType = FuelType.LPG,
                Mileage = 61200,
                OwnerId = customer3.Id
            }
        };

        await context.Vehicles.AddRangeAsync(demoVehicles);
        await context.SaveChangesAsync();
    }

    /// <summary>Recambios del almacén. El stock inicial es el de antes de las reparaciones demo.</summary>
    private static async Task EnsureSparePartsAsync(ApplicationDbContext context)
    {
        if (await context.SpareParts.AnyAsync())
        {
            return;
        }

        context.SpareParts.AddRange(
            new SparePart { Reference = "BOS-0451103", Name = "Filtro de aceite", Brand = "Bosch", UnitPrice = 14.50m, Stock = 20, MinStock = 5 },
            new SparePart { Reference = "BRE-P85020", Name = "Pastillas de freno", Brand = "Brembo", UnitPrice = 45.00m, Stock = 12, MinStock = 4 },
            new SparePart { Reference = "CAS-EDGE5W30-5L", Name = "Aceite 5W30 5L", Brand = "Castrol", UnitPrice = 38.90m, Stock = 15, MinStock = 3 },
            new SparePart { Reference = "ATE-DOT4-1L", Name = "Líquido de frenos DOT4 1L", Brand = "ATE", UnitPrice = 12.90m, Stock = 10, MinStock = 3 },
            new SparePart { Reference = "MAN-C25114", Name = "Filtro de aire", Brand = "Mann-Filter", UnitPrice = 18.75m, Stock = 14, MinStock = 4 },
            new SparePart { Reference = "NGK-ILKAR7B11", Name = "Bujía iridio", Brand = "NGK", UnitPrice = 8.40m, Stock = 24, MinStock = 8 },
            new SparePart { Reference = "MIC-PRIMACY4-2055516", Name = "Neumático 205/55 R16", Brand = "Michelin", UnitPrice = 92.00m, Stock = 16, MinStock = 4 },
            new SparePart { Reference = "PHI-12972PRC1", Name = "Bombilla H7 12V", Brand = "Philips", UnitPrice = 9.50m, Stock = 6, MinStock = 5 },
            new SparePart { Reference = "VAL-RET-3201", Name = "Retrovisor exterior izquierdo", Brand = "Valeo", UnitPrice = 74.30m, Stock = 2, MinStock = 1 }
        );
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Reparaciones demo: todos los estados y tipos, varios mecánicos y vehículos.
    /// Las piezas se añaden con Repair.AddPart, que descuenta el stock de cada recambio
    /// (así el stock final es coherente con las piezas usadas).
    /// </summary>
    private static async Task EnsureRepairsAsync(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        if (await context.Repairs.AnyAsync())
        {
            return;
        }

        var vehicles = await context.Vehicles.ToDictionaryAsync(vehicle => vehicle.LicensePlate);
        var parts = await context.SpareParts.ToDictionaryAsync(sparePart => sparePart.Name);
        var mechanic1 = await userManager.FindByNameAsync("mechanic");
        var mechanic2 = await userManager.FindByNameAsync("mechanic2");
        var mechanic3 = await userManager.FindByNameAsync("mechanic3");

        if (vehicles.Count == 0 || parts.Count == 0 || mechanic1 is null || mechanic2 is null || mechanic3 is null)
        {
            return;
        }

        // NewRepair(vehículo, mecánico, tipo, estado, descripción, días desde la apertura, días desde el cierre, km, horas, tarifa/hora)
        var repairs = new List<Repair>();

        // Renault Clio: dos reparaciones ya terminadas (el precio de la pieza en aquel momento era distinto al actual).
        var r1 = NewRepair(vehicles["1234ABC"], mechanic1, RepairType.OilChange, RepairStatus.Delivered,
            "Cambio de aceite y filtro", 60, 59, 72400, 1.0m, 45m);
        r1.AddPart(parts["Aceite 5W30 5L"], 1, 36.90m);
        r1.AddPart(parts["Filtro de aceite"], 1, 13.90m);
        repairs.Add(r1);

        var r2 = NewRepair(vehicles["1234ABC"], mechanic2, RepairType.BrakeFluidChange, RepairStatus.Completed,
            "Sustitución del líquido de frenos", 10, 9, 87300, 1.5m, 48m);
        r2.AddPart(parts["Líquido de frenos DOT4 1L"], 2);
        repairs.Add(r2);

        // Volkswagen Golf: una revisión entregada y un cambio de neumáticos en curso.
        var r3 = NewRepair(vehicles["5678DEF"], mechanic1, RepairType.GeneralInspection, RepairStatus.Delivered,
            "Revisión de los 40.000 km", 45, 44, 40100, 2.0m, 45m);
        r3.AddPart(parts["Filtro de aire"], 1, 17.90m);
        r3.AddPart(parts["Bujía iridio"], 4);
        repairs.Add(r3);

        var r4 = NewRepair(vehicles["5678DEF"], mechanic3, RepairType.Tires, RepairStatus.InProgress,
            "Cambio de los dos neumáticos delanteros", 1, null, 42300, 1.5m, 50m);
        r4.AddPart(parts["Neumático 205/55 R16"], 2);
        repairs.Add(r4);

        // Toyota Yaris: un cambio de aceite en curso (así el mecánico de ejemplo tiene trabajo abierto) y su primera revisión.
        var r5 = NewRepair(vehicles["9012GHI"], mechanic1, RepairType.OilChange, RepairStatus.InProgress,
            "Cambio de aceite y filtro", 0, null, 15800, 0.5m, 45m);
        r5.AddPart(parts["Filtro de aceite"], 1);
        repairs.Add(r5);

        var r6 = NewRepair(vehicles["9012GHI"], mechanic1, RepairType.GeneralInspection, RepairStatus.Delivered,
            "Primera revisión del vehículo", 120, 119, 7600, 1.0m, 45m);
        r6.AddPart(parts["Filtro de aire"], 1);
        repairs.Add(r6);

        // Seat León: mantenimiento entregado y frenos esperando recambios.
        var r7 = NewRepair(vehicles["3456JKL"], mechanic2, RepairType.OilChange, RepairStatus.Delivered,
            "Cambio de aceite y filtros", 90, 89, 101200, 1.5m, 48m);
        r7.AddPart(parts["Aceite 5W30 5L"], 1, 36.90m);
        r7.AddPart(parts["Filtro de aceite"], 1, 13.90m);
        r7.AddPart(parts["Filtro de aire"], 1, 17.90m);
        repairs.Add(r7);

        var r8 = NewRepair(vehicles["3456JKL"], mechanic2, RepairType.Other, RepairStatus.WaitingParts,
            "Cambio de pastillas y discos de freno; faltan los discos por recibir", 3, null, 112400, 2.5m, 48m);
        r8.AddPart(parts["Pastillas de freno"], 1);
        repairs.Add(r8);

        // Ford Focus: carrocería en curso y pintura pendiente.
        var r9 = NewRepair(vehicles["7890MNP"], mechanic3, RepairType.Bodywork, RepairStatus.InProgress,
            "Sustitución del retrovisor izquierdo y reparación de la aleta", 5, null, 134000, 6.0m, 50m);
        r9.AddPart(parts["Retrovisor exterior izquierdo"], 1);
        repairs.Add(r9);

        repairs.Add(NewRepair(vehicles["7890MNP"], mechanic1, RepairType.Painting, RepairStatus.Pending,
            "Pintado de la aleta delantera derecha", 2, null, 134000, 0m, 50m));

        // Tesla Model 3 y Dacia Sandero.
        var r11 = NewRepair(vehicles["2468RST"], mechanic1, RepairType.GeneralInspection, RepairStatus.Completed,
            "Revisión anual y sustitución del filtro de habitáculo", 7, 6, 38500, 1.5m, 52m);
        r11.AddPart(parts["Filtro de aire"], 1);
        repairs.Add(r11);

        var r12 = NewRepair(vehicles["1357VWX"], mechanic3, RepairType.Tires, RepairStatus.Delivered,
            "Cambio de los cuatro neumáticos", 30, 29, 59800, 2.0m, 45m);
        r12.AddPart(parts["Neumático 205/55 R16"], 4, 88.00m);
        repairs.Add(r12);

        var r13 = NewRepair(vehicles["1357VWX"], mechanic2, RepairType.Other, RepairStatus.Completed,
            "Sustitución de las bombillas de los faros (H7)", 4, 3, 61100, 0.5m, 45m);
        r13.AddPart(parts["Bombilla H7 12V"], 2);
        repairs.Add(r13);

        // Un solo SaveChanges guarda las reparaciones, sus piezas y el stock descontado de los recambios.
        context.Repairs.AddRange(repairs);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Crea una reparación demo con fechas relativas a hoy. Sin cierre (null) = todavía abierta.
    /// Las entregadas reciben fecha de entrega el día siguiente al cierre.
    /// </summary>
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
        var completedAt = completedDaysAgo is null ? (DateTime?)null : now.AddDays(-completedDaysAgo.Value);

        // Solo las reparaciones entregadas tienen fecha de entrega: siempre posterior al cierre y nunca futura.
        DateTime? deliveredAt = null;
        if (status == RepairStatus.Delivered && completedAt is { } completed)
        {
            var nextDay = completed.AddDays(1);
            deliveredAt = nextDay > now ? now : nextDay;
        }

        return new Repair
        {
            VehicleId = vehicle.Id,
            MechanicId = mechanic.Id,
            RepairType = type,
            Status = status,
            Description = description,
            OpenedAt = now.AddDays(-openedDaysAgo),
            CompletedAt = completedAt,
            DeliveredAt = deliveredAt,
            MileageAtEntry = mileageAtEntry,
            LaborHours = laborHours,
            HourlyRate = hourlyRate
        };
    }
}
