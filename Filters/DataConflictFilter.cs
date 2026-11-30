using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace G3AspNet.Filters;

/// <summary>
/// Convierte los conflictos al guardar (otra petición cambió los datos entre la lectura y la
/// escritura) en un aviso para el usuario. No se guarda nada: cada SaveChanges es una transacción.
/// </summary>
public sealed class DataConflictFilter(
    ITempDataDictionaryFactory tempDataFactory,
    ILogger<DataConflictFilter> logger) : IExceptionFilter
{
    private const int SqliteForeignKeyViolation = 787;
    private const int SqliteRestrictViolation = 1811; // Borrado impedido por una relación Restrict.
    private const int SqliteUniqueViolation = 2067;

    public const string ModifiedMeanwhile =
        "Otra persona ha modificado los datos mientras guardabas. Revisa el resultado y vuelve a intentarlo.";

    public const string AlreadyExists =
        "No se ha guardado: ya existe un registro con esos datos.";

    public const string RelatedDataChanged =
        "No se ha guardado: los datos relacionados han cambiado. Vuelve a intentarlo.";

    public void OnException(ExceptionContext context)
    {
        var message = context.Exception switch
        {
            DbUpdateConcurrencyException => ModifiedMeanwhile,
            DbUpdateException { InnerException: SqliteException { SqliteExtendedErrorCode: SqliteUniqueViolation } }
                => AlreadyExists,
            DbUpdateException
            {
                InnerException: SqliteException
                {
                    SqliteExtendedErrorCode: SqliteForeignKeyViolation or SqliteRestrictViolation
                }
            } => RelatedDataChanged,
            _ => null
        };

        if (message is null)
        {
            return;
        }

        logger.LogWarning(context.Exception, "Conflicto al guardar en {Path}.", context.HttpContext.Request.Path);
        tempDataFactory.GetTempData(context.HttpContext)["Error"] = message;
        context.Result = new RedirectToActionResult("Index", context.RouteData.Values["controller"]?.ToString(), null);
        context.ExceptionHandled = true;
    }
}
