namespace HotelOps.Api.Infrastructure;

/// <summary>
/// Her isteğe bir korelasyon kimliği verir (istemci X-Correlation-Id gönderdiyse onu kullanır).
/// Kimlik cevap başlığına yazılır ve log scope'una eklenir: bir hatayı kullanıcının ekranından loglara kadar izlemek için.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var id = context.Request.Headers.TryGetValue(HeaderName, out var v) && v.ToString() is { Length: > 0 and <= 64 } s ? s : context.TraceIdentifier;
        context.TraceIdentifier = id;
        context.Response.Headers[HeaderName] = id;

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            await next(context);
            var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            logger.LogInformation("HTTP {Method} {Path} responded {StatusCode} in {Elapsed:0} ms",
                context.Request.Method, context.Request.Path, context.Response.StatusCode, elapsed);
        }
    }
}
