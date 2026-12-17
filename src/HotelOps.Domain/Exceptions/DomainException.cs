namespace HotelOps.Domain.Exceptions;

/// <summary>
/// Domain kuralı ihlali. Domain katmanı Application'ı bilmediği için kendi exception'ı vardır.
/// Api'deki GlobalExceptionHandler bunu 409 Conflict'e çevirir: domain kuralları genelde
/// "kaydın mevcut durumu bu işleme izin vermiyor" anlamına gelir.
/// </summary>
public class DomainException(string message, string errorType = "domain-rule") : Exception(message)
{
    public string ErrorType { get; } = errorType;
}

/// <summary>Bir durum makinesinde izin verilmeyen geçiş (örn. Dirty oda doğrudan Ready yapılamaz).</summary>
public sealed class InvalidStateTransitionException(string entity, object from, object to)
    : DomainException($"{entity} cannot change status from {from} to {to}.", "invalid-state-transition");
