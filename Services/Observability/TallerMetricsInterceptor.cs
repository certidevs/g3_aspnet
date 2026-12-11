using System.Runtime.CompilerServices;
using G3AspNet.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace G3AspNet.Services.Observability;

/// <summary>
/// Registra métricas y eventos de negocio a partir de lo que se guarda en la base de datos:
/// altas de reparaciones, cambios de estado y recambios que bajan de su stock mínimo.
/// Así se cubren todas las rutas (iniciar, completar, editar...) sin repetir código en cada acción.
/// Los eventos se calculan antes de guardar y solo se emiten si el guardado termina bien.
/// </summary>
public sealed partial class TallerMetricsInterceptor(
    TallerTelemetry telemetry,
    ILogger<TallerMetricsInterceptor> logger) : SaveChangesInterceptor
{
    private readonly ConditionalWeakTable<DbContext, List<Action>> pending = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Emit(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        Emit(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => Discard(eventData.Context);

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Discard(eventData.Context);
        return Task.CompletedTask;
    }

    private void Collect(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var events = new List<Action>();

        foreach (var entry in context.ChangeTracker.Entries<Repair>())
        {
            var repair = entry.Entity;
            if (entry.State == EntityState.Added)
            {
                var type = repair.RepairType;
                // El Id solo existe después de guardar: se lee de la entidad al emitir.
                events.Add(() =>
                {
                    telemetry.RepairCreated(type);
                    LogRepairCreated(repair.Id, type.ToString());
                });
            }
            else if (entry.State == EntityState.Modified)
            {
                var status = entry.Property(r => r.Status);
                var (from, to) = (status.OriginalValue, status.CurrentValue);
                if (status.IsModified && from != to)
                {
                    events.Add(() =>
                    {
                        telemetry.RepairStatusChanged(from, to);
                        LogRepairStatusChanged(repair.Id, from.ToString(), to.ToString());
                    });
                }
            }
        }

        foreach (var entry in context.ChangeTracker.Entries<SparePart>())
        {
            if (entry.State != EntityState.Modified)
            {
                continue;
            }

            var part = entry.Entity;
            var stock = entry.Property(p => p.Stock);
            var (before, after, minimum) = (stock.OriginalValue, stock.CurrentValue, part.MinStock);
            if (stock.IsModified && before > minimum && after <= minimum)
            {
                events.Add(() =>
                {
                    telemetry.SparePartBelowMinimum();
                    LogLowStock(part.Id, part.Name, after, minimum);
                });
            }
        }

        if (events.Count > 0)
        {
            pending.AddOrUpdate(context, events);
        }
        else
        {
            pending.Remove(context);
        }
    }

    private void Emit(DbContext? context)
    {
        if (context is null || !pending.TryGetValue(context, out var events))
        {
            return;
        }

        pending.Remove(context);
        foreach (var emit in events)
        {
            emit();
        }
    }

    private void Discard(DbContext? context)
    {
        if (context is not null)
        {
            pending.Remove(context);
        }
    }

    // Eventos con EventId fijo: en Cloud Logging se filtran por jsonPayload.eventName y sirven para métricas basadas en logs.
    [LoggerMessage(EventId = 2001, EventName = "RepairCreated", Level = LogLevel.Information,
        Message = "Reparación {RepairId} dada de alta ({RepairType}).")]
    private partial void LogRepairCreated(int repairId, string repairType);

    [LoggerMessage(EventId = 2002, EventName = "RepairStatusChanged", Level = LogLevel.Information,
        Message = "Reparación {RepairId}: {FromStatus} → {ToStatus}.")]
    private partial void LogRepairStatusChanged(int repairId, string fromStatus, string toStatus);

    [LoggerMessage(EventId = 2003, EventName = "SparePartLowStock", Level = LogLevel.Warning,
        Message = "El recambio {SparePartId} ({SparePartName}) ha bajado de su stock mínimo: {Stock} de {MinStock}.")]
    private partial void LogLowStock(int sparePartId, string sparePartName, int stock, int minStock);
}
