namespace HotelOps.Application.Common.Exceptions;

// Her hata tipi ileride hangi HTTP koduna dönüşeceğini belirler:
//   NotFoundException        -> 404
//   ValidationException      -> 400
//   UnauthorizedException    -> 401
//   ForbiddenException       -> 403
//   ConflictException (+alt) -> 409
//   BusinessRuleException    -> 400  (Doküman Bölüm 31 tablosunda 422 yok; iş kuralı ihlalini de "geçersiz istek" sayıyoruz)

/// <summary>404 - Kayıt bulunamadı.</summary>
public sealed class NotFoundException(string entityName, object key)
    : AppException("Resource not found", $"{entityName} with id '{key}' was not found.", "not-found");

/// <summary>400 - İstek kurallara uymuyor. Alan bazlı hata listesi taşır.</summary>
public sealed class ValidationException(IReadOnlyDictionary<string, string[]> errors)
    : AppException("Validation failed", "One or more validation errors occurred.", "validation")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>401 - Kimlik doğrulanamadı (hatalı e-posta/parola gibi).</summary>
public sealed class UnauthorizedException(string message)
    : AppException("Unauthorized", message, "unauthorized");

/// <summary>403 - Kullanıcı kim olduğu belli ama bu işleme yetkisi yok (örn. başka otelin verisi).</summary>
public sealed class ForbiddenException(string message)
    : AppException("Forbidden", message, "forbidden");

/// <summary>400 - İş kuralı ihlali (örn. kapasite aşıldı).</summary>
public class BusinessRuleException(string message, string errorType = "business-rule", string title = "Business rule violation")
    : AppException(title, message, errorType);

/// <summary>409 - Mevcut durumla çakışma (örn. oda dolu, kayıt başkası tarafından değiştirilmiş).</summary>
public class ConflictException(string message, string errorType = "conflict", string title = "Conflict")
    : AppException(title, message, errorType);

/// <summary>409 - Oda istenen tarihlerde müsait değil.</summary>
public sealed class RoomNotAvailableException(string message)
    : ConflictException(message, "room-conflict", "Room reservation conflict");

/// <summary>409 - Rezervasyon bu işlem için uygun durumda değil (örn. CheckedOut rezervasyonu tekrar check-out).</summary>
public sealed class ReservationStateException(string message)
    : ConflictException(message, "reservation-state", "Invalid reservation state");

/// <summary>409 - Aynı kaydı iki kullanıcı aynı anda değiştirmeye çalıştı (RowVersion).</summary>
public sealed class ConcurrencyException(string message = "The record was modified by another user. Please reload and try again.")
    : ConflictException(message, "concurrency", "Concurrency conflict");

/// <summary>400 - Ödeme kuralı ihlali.</summary>
public sealed class PaymentException(string message)
    : BusinessRuleException(message, "payment", "Payment error");
