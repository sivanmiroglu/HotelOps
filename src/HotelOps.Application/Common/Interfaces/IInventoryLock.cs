namespace HotelOps.Application.Common.Interfaces;

/// <summary>
/// Overbooking koruması (Doküman Bölüm 12). Aynı otel + oda tipi için aynı anda yalnızca BİR istek
/// "müsaitlik kontrol et → rezervasyonu yaz" adımlarını çalıştırabilir.
/// Infrastructure tarafı bunu SQL Server transaction'ı + sp_getapplock ile yapar.
/// </summary>
public interface IInventoryLock
{
    /// <summary>Transaction başlatır ve verilen oda tiplerini kilitler (deadlock olmasın diye Id sırasıyla).</summary>
    Task<IInventoryLockHandle> AcquireAsync(long hotelId, IEnumerable<long> roomTypeIds, CancellationToken ct = default);
}

public interface IInventoryLockHandle : IAsyncDisposable
{
    /// <summary>Transaction'ı onaylar; kilitler transaction ile birlikte bırakılır. Commit edilmezse dispose rollback yapar.</summary>
    Task CommitAsync(CancellationToken ct = default);
}

public enum DocumentSequence { Reservation, Invoice }

/// <summary>Benzersiz, sıralı belge numaraları: RSV-2026-000001, INV-2026-000001 (SQL Server SEQUENCE).</summary>
public interface IDocumentNumberGenerator
{
    Task<string> NextAsync(DocumentSequence sequence, int year, CancellationToken ct = default);
}

public sealed record GatewayResult(bool Success, string? TransactionId, string? Error);

/// <summary>Ödeme sağlayıcısı (POS / sanal POS). Projede sahte bir implementasyon var: referans "FAIL" ise reddeder.</summary>
public interface IPaymentGateway
{
    Task<GatewayResult> ChargeAsync(decimal amount, string currency, string? reference, CancellationToken ct = default);
    Task<GatewayResult> RefundAsync(string? originalTransactionId, decimal amount, CancellationToken ct = default);
}
