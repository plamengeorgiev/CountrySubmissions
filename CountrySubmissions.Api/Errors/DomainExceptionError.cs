using CountrySubmissions.Api.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CountrySubmissions.Api.Errors;

public class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    private const int SqliteUniqueViolation = 2067;
    private const string ChangedMessage = "The record was changed by someone else. Reload and try again.";

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, detail) = exception switch
        {
            InvalidInputException => (400, exception.Message),
            ForbiddenException => (403, exception.Message),
            NotFoundException => (404, exception.Message),
            WorkflowConflictException => (409, exception.Message),
            DbUpdateConcurrencyException => (409, ChangedMessage),
            DbUpdateException { InnerException: SqliteException { SqliteExtendedErrorCode: SqliteUniqueViolation } }
                => (409, ChangedMessage),
            _ => (500, "")
        };

        if (status == 500)
            return false;   // not ours: the default handler returns a generic 500

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = status, Detail = detail }
        });
    }
}