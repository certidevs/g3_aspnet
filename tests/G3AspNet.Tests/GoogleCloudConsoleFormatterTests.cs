using System.Diagnostics;
using System.Text.Json;
using G3AspNet.Services.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace G3AspNet.Tests;

/// <summary>Formato de log JSON para Cloud Logging: nivel, enlace con la traza y Error Reporting.</summary>
public sealed class GoogleCloudConsoleFormatterTests
{
    private static JsonElement Format(
        LogLevel level,
        Exception? exception = null,
        string? projectId = "demo-project",
        params KeyValuePair<string, object?>[] values)
    {
        var formatter = new GoogleCloudConsoleFormatter(new StaticMonitor(new GoogleCloudConsoleFormatterOptions
        {
            ProjectId = projectId,
            ServiceName = "g3-aspnet",
            ServiceVersion = "rev-1"
        }));
        var state = values.Append(new KeyValuePair<string, object?>("{OriginalFormat}", "plantilla")).ToList();
        var entry = new LogEntry<List<KeyValuePair<string, object?>>>(
            level, "G3AspNet.Prueba", new EventId(2002, "RepairStatusChanged"), state, exception, (_, _) => "Mensaje de prueba");

        using var writer = new StringWriter();
        formatter.Write(entry, null, writer);
        var line = writer.ToString();

        Assert.Single(line.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        return JsonDocument.Parse(line).RootElement;
    }

    [Theory]
    [InlineData(LogLevel.Debug, "DEBUG")]
    [InlineData(LogLevel.Information, "INFO")]
    [InlineData(LogLevel.Warning, "WARNING")]
    [InlineData(LogLevel.Error, "ERROR")]
    [InlineData(LogLevel.Critical, "CRITICAL")]
    public void WritesOneJsonLine_WithCloudLoggingSeverity(LogLevel level, string severity)
    {
        var json = Format(level);

        Assert.Equal(severity, json.GetProperty("severity").GetString());
        Assert.Equal("Mensaje de prueba", json.GetProperty("message").GetString());
        Assert.Equal("RepairStatusChanged", json.GetProperty("eventName").GetString());
        Assert.Equal(2002, json.GetProperty("eventId").GetInt32());
    }

    [Fact]
    public void LinksTheLogToTheCurrentTrace()
    {
        using var activity = new Activity("prueba").SetIdFormat(ActivityIdFormat.W3C).Start();

        var json = Format(LogLevel.Information);

        Assert.Equal($"projects/demo-project/traces/{activity.TraceId.ToHexString()}",
            json.GetProperty("logging.googleapis.com/trace").GetString());
        Assert.Equal(activity.SpanId.ToHexString(), json.GetProperty("logging.googleapis.com/spanId").GetString());
    }

    [Fact]
    public void WithoutProject_KeepsTheTraceIdAsPlainField()
    {
        using var activity = new Activity("prueba").SetIdFormat(ActivityIdFormat.W3C).Start();

        var json = Format(LogLevel.Information, projectId: null);

        Assert.False(json.TryGetProperty("logging.googleapis.com/trace", out _));
        Assert.Equal(activity.TraceId.ToHexString(), json.GetProperty("traceId").GetString());
    }

    [Fact]
    public void KeepsTemplateValuesAsQueryableData()
    {
        var json = Format(LogLevel.Information, values:
        [
            new("RepairId", 42),
            new("ToStatus", "Completed"),
            new("Total", 120.5m)
        ]);

        var data = json.GetProperty("data");
        Assert.Equal(42, data.GetProperty("RepairId").GetInt32());
        Assert.Equal("Completed", data.GetProperty("ToStatus").GetString());
        Assert.Equal(120.5m, data.GetProperty("Total").GetDecimal());
        Assert.False(data.TryGetProperty("{OriginalFormat}", out _));
    }

    [Fact]
    public void ErrorWithException_IsSentToErrorReporting()
    {
        Exception exception;
        try { throw new InvalidOperationException("fallo de prueba"); }
        catch (InvalidOperationException caught) { exception = caught; }

        var json = Format(LogLevel.Error, exception);

        Assert.Contains("ReportedErrorEvent", json.GetProperty("@type").GetString());
        Assert.Equal("g3-aspnet", json.GetProperty("serviceContext").GetProperty("service").GetString());
        Assert.Equal("rev-1", json.GetProperty("serviceContext").GetProperty("version").GetString());
        // La traza de pila va en el mensaje: Error Reporting la necesita para agrupar.
        Assert.Contains("fallo de prueba", json.GetProperty("message").GetString());
        Assert.Contains("ErrorWithException_IsSentToErrorReporting", json.GetProperty("message").GetString());
    }

    [Fact]
    public void WarningWithException_IsNotAnErrorReport()
    {
        var json = Format(LogLevel.Warning, new TimeoutException("lento"));

        Assert.False(json.TryGetProperty("@type", out _));
    }

    private sealed class StaticMonitor(GoogleCloudConsoleFormatterOptions value)
        : IOptionsMonitor<GoogleCloudConsoleFormatterOptions>
    {
        public GoogleCloudConsoleFormatterOptions CurrentValue => value;

        public GoogleCloudConsoleFormatterOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<GoogleCloudConsoleFormatterOptions, string?> listener) => null;
    }
}
