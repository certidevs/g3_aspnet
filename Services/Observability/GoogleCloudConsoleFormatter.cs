using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

namespace G3AspNet.Services.Observability;

/// <summary>Opciones del formato de log para Google Cloud.</summary>
public sealed class GoogleCloudConsoleFormatterOptions : ConsoleFormatterOptions
{
    /// <summary>Proyecto de Google Cloud. Hace falta para enlazar cada log con su traza en Cloud Trace.</summary>
    public string? ProjectId { get; set; }

    /// <summary>Nombre del servicio que verá Error Reporting.</summary>
    public string ServiceName { get; set; } = "g3-aspnet";

    /// <summary>Versión desplegada (en Cloud Run, la revisión).</summary>
    public string? ServiceVersion { get; set; }
}

/// <summary>
/// Escribe cada log como una línea JSON con los campos especiales que entiende Cloud Logging:
/// <c>severity</c> (nivel), <c>logging.googleapis.com/trace</c> (enlace con la traza de la petición)
/// y, para los errores con excepción, el tipo de Error Reporting para que se agrupen allí solos.
/// Con el formato por defecto cada línea de una traza de pila llegaba como un log distinto y sin nivel.
/// </summary>
public sealed class GoogleCloudConsoleFormatter : ConsoleFormatter, IDisposable
{
    public const string FormatterName = "googlecloud";

    private const string ErrorReportingType =
        "type.googleapis.com/google.devtools.clouderrorreporting.v1beta1.ReportedErrorEvent";

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        // Mantiene legibles las tildes y la ñ; el JSON va a la salida estándar, no a una página web.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IDisposable? reloadToken;
    private GoogleCloudConsoleFormatterOptions options;

    public GoogleCloudConsoleFormatter(IOptionsMonitor<GoogleCloudConsoleFormatterOptions> monitor)
        : base(FormatterName)
    {
        options = monitor.CurrentValue;
        reloadToken = monitor.OnChange(updated => options = updated);
    }

    public override void Write<TState>(in LogEntry<TState> logEntry, IExternalScopeProvider? scopeProvider, TextWriter textWriter)
    {
        var message = logEntry.Formatter(logEntry.State, logEntry.Exception);
        if (string.IsNullOrEmpty(message) && logEntry.Exception is null)
        {
            return;
        }

        var current = options;
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteString("severity", ToSeverity(logEntry.LogLevel));
            // La traza de pila va dentro del mensaje: así la detecta Error Reporting.
            writer.WriteString("message", logEntry.Exception is null ? message : $"{message}\n{logEntry.Exception}");
            writer.WriteString("time", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            writer.WriteString("category", logEntry.Category);

            if (logEntry.EventId.Id != 0)
            {
                writer.WriteNumber("eventId", logEntry.EventId.Id);
            }

            if (!string.IsNullOrEmpty(logEntry.EventId.Name))
            {
                writer.WriteString("eventName", logEntry.EventId.Name);
            }

            WriteTrace(writer, Activity.Current, current.ProjectId);

            if (logEntry.Exception is not null && logEntry.LogLevel >= LogLevel.Error)
            {
                writer.WriteString("@type", ErrorReportingType);
                writer.WriteStartObject("serviceContext");
                writer.WriteString("service", current.ServiceName);
                if (!string.IsNullOrEmpty(current.ServiceVersion))
                {
                    writer.WriteString("version", current.ServiceVersion);
                }

                writer.WriteEndObject();
            }

            if (logEntry.State is IReadOnlyList<KeyValuePair<string, object?>> state)
            {
                WriteProperties(writer, "data", state);
            }

            if (current.IncludeScopes && scopeProvider is not null)
            {
                WriteScopes(writer, scopeProvider);
            }

            writer.WriteEndObject();
        }

        textWriter.Write(Encoding.UTF8.GetString(buffer.WrittenSpan));
        textWriter.Write(Environment.NewLine);
    }

    public void Dispose() => reloadToken?.Dispose();

    internal static string ToSeverity(LogLevel level) => level switch
    {
        LogLevel.Trace or LogLevel.Debug => "DEBUG",
        LogLevel.Information => "INFO",
        LogLevel.Warning => "WARNING",
        LogLevel.Error => "ERROR",
        LogLevel.Critical => "CRITICAL",
        _ => "DEFAULT"
    };

    private static void WriteTrace(Utf8JsonWriter writer, Activity? activity, string? projectId)
    {
        if (activity is null || activity.IdFormat != ActivityIdFormat.W3C)
        {
            return;
        }

        var traceId = activity.TraceId.ToHexString();
        if (!string.IsNullOrEmpty(projectId))
        {
            writer.WriteString("logging.googleapis.com/trace", $"projects/{projectId}/traces/{traceId}");
        }
        else
        {
            writer.WriteString("traceId", traceId);
        }

        writer.WriteString("logging.googleapis.com/spanId", activity.SpanId.ToHexString());
        writer.WriteBoolean("logging.googleapis.com/trace_sampled", activity.Recorded);
    }

    /// <summary>Valores de la plantilla ({UserId}, {RepairId}...): en Cloud Logging se filtran como jsonPayload.data.UserId.</summary>
    private static void WriteProperties(Utf8JsonWriter writer, string name, IReadOnlyList<KeyValuePair<string, object?>> properties)
    {
        var started = false;
        foreach (var (key, value) in properties)
        {
            if (key == "{OriginalFormat}")
            {
                continue;
            }

            if (!started)
            {
                writer.WriteStartObject(name);
                started = true;
            }

            WriteValue(writer, key, value);
        }

        if (started)
        {
            writer.WriteEndObject();
        }
    }

    private static void WriteScopes(Utf8JsonWriter writer, IExternalScopeProvider scopeProvider)
    {
        var values = new Dictionary<string, object?>();
        scopeProvider.ForEachScope(static (scope, collected) =>
        {
            if (scope is IEnumerable<KeyValuePair<string, object?>> pairs)
            {
                foreach (var (key, value) in pairs)
                {
                    // TraceId y SpanId ya van en los campos propios de Cloud Logging.
                    if (key is not ("{OriginalFormat}" or "TraceId" or "SpanId" or "ParentId"))
                    {
                        collected[key] = value;
                    }
                }
            }
        }, values);

        if (values.Count == 0)
        {
            return;
        }

        writer.WriteStartObject("scope");
        foreach (var (key, value) in values)
        {
            WriteValue(writer, key, value);
        }

        writer.WriteEndObject();
    }

    private static void WriteValue(Utf8JsonWriter writer, string key, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNull(key);
                break;
            case bool flag:
                writer.WriteBoolean(key, flag);
                break;
            case int or long or short or byte or uint or ulong or ushort or sbyte:
                writer.WriteNumber(key, Convert.ToInt64(value, CultureInfo.InvariantCulture));
                break;
            case double or float:
                writer.WriteNumber(key, Convert.ToDouble(value, CultureInfo.InvariantCulture));
                break;
            case decimal number:
                writer.WriteNumber(key, number);
                break;
            default:
                writer.WriteString(key, Convert.ToString(value, CultureInfo.InvariantCulture));
                break;
        }
    }
}
