using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Weather.Domain;
using Weather.Eccodes;

namespace Weather.Api;

/// <summary>Zamienia wyjątki domenowe na odpowiedzi ProblemDetails z właściwym kodem HTTP.</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            ForecastDataNotFoundException => (StatusCodes.Status404NotFound, "Brak danych"),
            ArgumentException or FormatException or BadHttpRequestException =>
                (StatusCodes.Status400BadRequest, "Niepoprawne zapytanie"),
            NotSupportedException => (StatusCodes.Status422UnprocessableEntity, "Nieobsługiwany format danych"),
            HttpRequestException or TaskCanceledException when !ct.IsCancellationRequested =>
                (StatusCodes.Status502BadGateway, "Błąd komunikacji z dostawcą danych"),
            DllNotFoundException => (StatusCodes.Status503ServiceUnavailable, "Biblioteka ecCodes niedostępna"),
            GribException => (StatusCodes.Status500InternalServerError, "Błąd dekodowania GRIB"),
            _ => (StatusCodes.Status500InternalServerError, "Błąd serwera"),
        };

        if (status >= 500)
        {
            logger.LogError(exception, "Błąd podczas obsługi {Path}", http.Request.Path);
        }

        http.Response.StatusCode = status;
        http.Response.Headers.CacheControl = "no-store";
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = exception.Message },
        });
    }
}
