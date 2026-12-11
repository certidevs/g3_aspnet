using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using G3AspNet.Authorization;
using G3AspNet.Data;
using G3AspNet.Filters;
using G3AspNet.Localization;
using G3AspNet.Models;
using G3AspNet.Services;
using G3AspNet.Services.Invoices;
using G3AspNet.Services.Observability;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Trazas, métricas y logs con OpenTelemetry (docs/observabilidad.md).
builder.AddObservability();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("No se ha configurado la conexión DefaultConnection.");
var databaseProvider = builder.Configuration.GetValue("Database:Provider", "Sqlite")!;
var isPostgreSql = databaseProvider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase)
    || databaseProvider.Equals("Postgres", StringComparison.OrdinalIgnoreCase);

// DbContext es scoped: una petición HTTP usa la misma unidad de trabajo de EF Core.
builder.Services.AddDbContext<ApplicationDbContext>((services, options) =>
{
    if (isPostgreSql)
    {
        options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure());
    }
    else
    {
        options.UseSqlite(connectionString);
    }

    // Métricas de negocio (altas, cambios de estado, stock bajo) a partir de lo que se guarda.
    options.AddInterceptors(services.GetRequiredService<TallerMetricsInterceptor>());
});

// Persiste las claves que cifran cookies y tokens antiforgery en la base de datos
// para que sobrevivan a reinicios y escalado horizontal en Cloud Run.
builder.Services.AddDataProtection()
    .SetApplicationName("G3AspNet")
    .PersistKeysToDbContext<ApplicationDbContext>();

// Sondas de salud: /health/live (liveness) y /health/ready (readiness con comprobación de BD).
// Se evita /healthz porque Google Front End (Cloud Run) reserva esa ruta exacta.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<ApplicationDbContext>("database", tags: ["ready"]);

// Identity gestiona usuarios, cookies de sesión, contraseñas, 2FA y roles.
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<SpanishIdentityErrorDescriber>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/account/login";
    options.AccessDeniedPath = "/account/accessdenied";
    options.Cookie.Name = "G3AspNet.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Events.OnValidatePrincipal = async context =>
    {
        // Preserva la validación del SecurityStamp para que cambios de rol o baja invaliden cookies previas.
        await SecurityStampValidator.ValidatePrincipalAsync(context);
        if (context.Principal is null)
        {
            return;
        }

        var userManager = context.HttpContext.RequestServices
            .GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.GetUserAsync(context.Principal);
        if (user is null || !user.IsActive)
        {
            context.RejectPrincipal();
        }
    };
});

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(2);
});

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy(PolicyNames.GestionTaller, policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole(RoleNames.Admin, RoleNames.Mechanic));

    options.AddPolicy(PolicyNames.SoloAdmin, policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole(RoleNames.Admin));
});

builder.Services.AddScoped<IAuthorizationHandler, VehicleAuthorizationHandler>();
builder.Services.AddScoped<IAuthorizationHandler, RepairAuthorizationHandler>();
builder.Services.AddScoped<IAuthorizationHandler, RepairPartAuthorizationHandler>();

builder.Services.AddControllersWithViews(options =>
{
    // Protege automáticamente los formularios POST contra peticiones falsificadas.
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    // Dos peticiones simultáneas sobre los mismos datos acaban en un aviso, no en un error 500.
    options.Filters.Add<DataConflictFilter>();
    SpanishValidationMessages.Configure(options);
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var imageStorageSection = builder.Configuration.GetSection("FileUploads:Images");
builder.Services.Configure<ImageStorageOptions>(imageStorageSection);
var maxImageSize = (imageStorageSection.Get<ImageStorageOptions>() ?? new ImageStorageOptions())
    .GetEffectiveMaxFileSizeBytes();
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = maxImageSize + (512 * 1024);
});
builder.Services.AddSingleton<ImageStorage>();
builder.Services.AddScoped<UserService>();

// Página de inicio. TimeProvider permite fijar la hora en las pruebas.
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.Configure<DashboardOptions>(builder.Configuration.GetSection("Dashboard"));
builder.Services.AddSingleton<WorkshopClock>();
builder.Services.Configure<WorkshopOptions>(builder.Configuration.GetSection("Taller"));
builder.Services.AddSingleton<WorkshopSchedule>();
builder.Services.AddScoped<DashboardService>();

// Facturas en PDF. La licencia Community de QuestPDF solo vale si se cumplen sus condiciones:
// https://www.questpdf.com/license/
QuestPDF.Settings.License = LicenseType.Community;
builder.Services.Configure<InvoiceOptions>(builder.Configuration.GetSection("Invoice"));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Las respuestas 4xx y 5xx sin contenido (404, 429...) se completan con una página propia.
app.UseStatusCodePagesWithReExecute("/Home/ErrorStatus/{0}");

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
}).AllowAnonymous();

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).AllowAnonymous();

// Imágenes subidas cuyo archivo ya no está en disco (Cloud Run lo borra al reiniciar): se sirven desde la base.
// UseStaticFiles atiende antes las que sí están en disco, así que esta ruta solo se usa como respaldo.
app.MapGet("/uploads/{folder}/{fileName}", async (string folder, string fileName, ImageStorage images, HttpContext http) =>
{
    var image = await images.FindStoredAsync(folder, fileName, http.RequestAborted);
    if (image is null)
    {
        return Results.NotFound();
    }

    // El nombre es aleatorio y nunca se reutiliza: la imagen no cambia y se puede cachear.
    http.Response.Headers.CacheControl = "public, max-age=604800";
    return Results.File(image.Content, image.ContentType);
}).AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

if (!isPostgreSql)
{
    var appDataDirectory = Path.Combine(app.Environment.ContentRootPath, "App_Data");
    Directory.CreateDirectory(appDataDirectory);
}

using (var scope = app.Services.CreateScope())
{
    await DbInitializer.InitializeAsync(scope.ServiceProvider);
}

app.Run();

public partial class Program;
