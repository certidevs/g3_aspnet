using System.Reflection;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace G3AspNet.Services.Observability;

/// <summary>
/// Observabilidad de la aplicación: trazas, métricas y logs con OpenTelemetry.
/// <list type="bullet">
/// <item>Siempre: instrumentación de ASP.NET Core, EF Core, Npgsql y las métricas propias del taller.</item>
/// <item>Si existe <c>OTEL_EXPORTER_OTLP_ENDPOINT</c>: se exportan por OTLP (panel de Aspire en local,
/// colector de OpenTelemetry en Cloud Run).</item>
/// <item>Si <c>Observability:LogFormat</c> es <c>GoogleCloud</c>: logs JSON de una línea para Cloud Logging.</item>
/// </list>
/// Ver docs/observabilidad.md.
/// </summary>
public static class ObservabilityExtensions
{
    // Peticiones que no aportan nada en una traza y solo generan ruido y coste.
    private static readonly string[] IgnoredPathPrefixes =
        ["/health", "/lib", "/css", "/js", "/images", "/favicon"];

    public static WebApplicationBuilder AddObservability(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("Observability");
        var serviceName = settings["ServiceName"] is { Length: > 0 } name ? name : "g3-aspnet";
        // En Cloud Run, K_REVISION identifica el despliegue exacto (g3-aspnet-00042-abc).
        var serviceVersion = Environment.GetEnvironmentVariable("K_REVISION")
            ?? Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? "dev";

        builder.Services.AddSingleton<TallerTelemetry>();
        builder.Services.AddSingleton<TallerMetricsInterceptor>();

        // El destino y el protocolo se leen de las variables estándar OTEL_EXPORTER_OTLP_ENDPOINT y _PROTOCOL.
        var exportOtlp = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(serviceName, serviceVersion: serviceVersion)
                .AddAttributes(new Dictionary<string, object>
                {
                    ["deployment.environment.name"] = builder.Environment.EnvironmentName
                }))
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(TallerTelemetry.ActivitySourceName, "Npgsql")
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        options.Filter = context => ShouldTrace(context.Request.Path);
                        options.EnrichWithHttpResponse = (activity, response) =>
                            activity.DisplayName = DisplayName(response.HttpContext.Request);
                    });
                if (exportOtlp)
                {
                    tracing.AddOtlpExporter();
                }
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    // Medidores que .NET ya publica de serie: memoria, GC e hilos; consultas de EF Core; conexiones de Npgsql.
                    .AddMeter("System.Runtime", "Microsoft.EntityFrameworkCore", "Npgsql", TallerTelemetry.MeterName);
                if (exportOtlp)
                {
                    metrics.AddOtlpExporter();
                }
            });

        // En Cloud Run los logs ya llegan a Cloud Logging por la salida estándar: Observability:OtlpLogs=false evita duplicarlos.
        if (exportOtlp && settings.GetValue("OtlpLogs", true))
        {
            builder.Logging.AddOpenTelemetry(logging =>
            {
                logging.IncludeFormattedMessage = true;
                logging.IncludeScopes = true;
                logging.AddOtlpExporter();
            });
        }

        if (string.Equals(settings["LogFormat"], "GoogleCloud", StringComparison.OrdinalIgnoreCase))
        {
            var projectId = settings["GoogleCloudProjectId"] is { Length: > 0 } project
                ? project
                : Environment.GetEnvironmentVariable("GOOGLE_CLOUD_PROJECT");

            builder.Logging
                .AddConsole(options => options.FormatterName = GoogleCloudConsoleFormatter.FormatterName)
                .AddConsoleFormatter<GoogleCloudConsoleFormatter, GoogleCloudConsoleFormatterOptions>(options =>
                {
                    options.ProjectId = projectId;
                    options.ServiceName = serviceName;
                    options.ServiceVersion = serviceVersion;
                    options.IncludeScopes = true;
                });
        }

        return builder;
    }

    public static bool ShouldTrace(PathString path) =>
        !IgnoredPathPrefixes.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Nombre legible de la petición en la traza. Con la ruta convencional de MVC todas las páginas comparten
    /// la plantilla «{controller=Home}/{action=Index}/{id?}»; aquí se usa el controlador y la acción reales.
    /// Nunca incluye identificadores, para que el número de nombres distintos siga siendo pequeño.
    /// </summary>
    public static string DisplayName(HttpRequest request)
    {
        var values = request.RouteValues;
        if (values.TryGetValue("controller", out var controller) && values.TryGetValue("action", out var action))
        {
            return $"{request.Method} {controller}/{action}";
        }

        // Sin controlador (endpoints mínimos o archivos subidos): solo el primer tramo de la ruta.
        var firstSegment = request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return firstSegment is null ? $"{request.Method} /" : $"{request.Method} /{firstSegment}";
    }
}
