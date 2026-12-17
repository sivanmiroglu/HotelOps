namespace HotelOps.Application.Common.Exceptions;

/// <summary>
/// Uygulamanın bilinçli olarak fırlattığı tüm hataların atası.
/// Api'deki GlobalExceptionHandler bu sınıftan türeyen hataları yakalayıp
/// uygun HTTP status koduyla ProblemDetails formatına çevirir (Doküman Bölüm 32 ve 40).
/// </summary>
public abstract class AppException(string title, string message, string errorType) : Exception(message)
{
    /// <summary>Kısa, sabit başlık. Örn: "Room reservation conflict".</summary>
    public string Title { get; } = title;

    /// <summary>ProblemDetails.type alanının sonuna eklenir. Örn: "room-conflict".</summary>
    public string ErrorType { get; } = errorType;
}
