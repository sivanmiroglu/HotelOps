using HotelOps.Application.Common.Exceptions;
using HotelOps.Domain.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Api.Infrastructure;

/// <summary>
/// Tüm yakalanmamış hataları tek bir yerde ProblemDetails formatına çevirir (Doküman Bölüm 32 ve 40).
/// Controller'larda try/catch yazmayız; servis hata fırlatır, burası uygun HTTP koduna dönüştürür.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const string ErrorTypeBaseUri = "https://hotelops/errors/";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            ValidationException ex => new ValidationProblemDetails(ex.Errors.ToDictionary(k => k.Key, v => v.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = ex.Title,
                Detail = ex.Message,
                Type = ErrorTypeBaseUri + ex.ErrorType,
            },
            AppException ex => new ProblemDetails
            {
                Status = MapStatusCode(ex),
                Title = ex.Title,
                Detail = ex.Message,
                Type = ErrorTypeBaseUri + ex.ErrorType,
            },
            // Domain kuralı ihlali (örn. Dirty oda doğrudan Ready yapılamaz): kaydın mevcut durumu izin vermiyor -> 409.
            DomainException ex => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Domain rule violation",
                Detail = ex.Message,
                Type = ErrorTypeBaseUri + ex.ErrorType,
            },
            // Unique index ihlali (2601/2627): servisteki ön kontrolü iki eşzamanlı istek birlikte geçtiyse
            // veritabanı ikincisini reddeder. Kullanıcıya 500 değil anlamlı bir 409 dönüyoruz.
            DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } } => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Duplicate record",
                Detail = "A record with the same unique value already exists.",
                Type = ErrorTypeBaseUri + "duplicate",
            },
            // EF Core RowVersion çakışması: başka biri kaydı biz okuduktan sonra değiştirmiş (Doküman Bölüm 43).
            DbUpdateConcurrencyException => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Concurrency conflict",
                Detail = "The record was modified by another user. Please reload and try again.",
                Type = ErrorTypeBaseUri + "concurrency",
            },
            // Beklenmeyen hata: detayı kullanıcıya GÖSTERMEYİZ (stack trace, SQL vb. sızmasın), sadece logluyoruz.
            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred",
                Type = ErrorTypeBaseUri + "internal",
            },
        };

        if (problem.Status >= 500)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        else
            logger.LogWarning("Request failed with {StatusCode}: {Title} - {Detail}", problem.Status, problem.Title, problem.Detail);

        httpContext.Response.StatusCode = problem.Status!.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static int MapStatusCode(AppException exception) => exception switch
    {
        NotFoundException => StatusCodes.Status404NotFound,
        UnauthorizedException => StatusCodes.Status401Unauthorized,
        ForbiddenException => StatusCodes.Status403Forbidden,
        ConflictException => StatusCodes.Status409Conflict,
        BusinessRuleException => StatusCodes.Status400BadRequest,
        _ => StatusCodes.Status400BadRequest,
    };
}
