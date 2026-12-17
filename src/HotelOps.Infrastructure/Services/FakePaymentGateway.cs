using HotelOps.Application.Common.Interfaces;

namespace HotelOps.Infrastructure.Services;

/// <summary>
/// Gerçek POS entegrasyonu yerine sahte sağlayıcı (Doküman: ödeme entegrasyonu kapsam dışı, simülasyon yeterli).
/// Referans "FAIL" ise reddeder; böylece hata senaryosu demo ve testte gösterilebilir.
/// </summary>
public sealed class FakePaymentGateway : IPaymentGateway
{
    public Task<GatewayResult> ChargeAsync(decimal amount, string currency, string? reference, CancellationToken ct = default) =>
        Task.FromResult(string.Equals(reference, "FAIL", StringComparison.OrdinalIgnoreCase)
            ? new GatewayResult(false, null, "Card declined by issuer (simulated).")
            : new GatewayResult(true, $"TX-{Guid.NewGuid():N}"[..19], null));

    public Task<GatewayResult> RefundAsync(string? originalTransactionId, decimal amount, CancellationToken ct = default) =>
        Task.FromResult(new GatewayResult(true, $"RF-{Guid.NewGuid():N}"[..19], null));
}
