namespace HotelOps.Domain.Pricing;

/// <summary>Bir gecenin fiyat kırılımı. Rezervasyonda ReservationNight olarak snapshot'ı saklanır.</summary>
public sealed record NightPrice(DateOnly StayDate, decimal BaseRate, decimal DiscountAmount, decimal TaxAmount, decimal NetAmount);

public sealed record PriceBreakdown(
    IReadOnlyList<NightPrice> Nights,
    decimal SubTotal,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal GrandTotal)
{
    public int NightCount => Nights.Count;
}

/// <summary>
/// Fiyat hesaplama algoritması (Doküman Bölüm 10). Saf C#: veritabanı yok, tarih yok, sadece matematik.
/// Bu yüzden unit test ile her köşe durumu kolayca doğrulanır.
///
///   RoomSubtotal       = Σ NightlyRate(d)              d = CheckIn .. CheckOut-1
///   DiscountedSubtotal = RoomSubtotal − Discount
///   Tax                = DiscountedSubtotal × TaxRate
///   GrandTotal         = DiscountedSubtotal + Tax      (+ ek ücretler, Sprint 8)
///
/// İndirim gecelere fiyatlarıyla orantılı dağıtılır, kuruş farkı son geceye yazılır. Böylece
/// gece toplamları her zaman genel toplama kuruşu kuruşuna eşit olur.
/// </summary>
public static class PriceCalculator
{
    public static PriceBreakdown Calculate(IReadOnlyList<(DateOnly Date, decimal Rate)> nightlyRates, decimal discount, decimal taxRate)
    {
        if (nightlyRates.Count == 0)
            throw new ArgumentException("At least one night is required.", nameof(nightlyRates));
        if (discount < 0)
            throw new ArgumentOutOfRangeException(nameof(discount), "Discount cannot be negative.");
        if (taxRate is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(taxRate), "Tax rate must be between 0 and 1.");

        var subTotal = nightlyRates.Sum(n => n.Rate);
        if (discount > subTotal)
            throw new ArgumentOutOfRangeException(nameof(discount), "Discount cannot exceed the room subtotal.");

        var nights = new List<NightPrice>(nightlyRates.Count);
        var discountLeft = discount;

        for (var i = 0; i < nightlyRates.Count; i++)
        {
            var (date, rate) = nightlyRates[i];
            var isLast = i == nightlyRates.Count - 1;

            var nightDiscount = isLast || subTotal == 0
                ? discountLeft
                : Round(discount * rate / subTotal);
            discountLeft -= nightDiscount;

            var taxable = rate - nightDiscount;
            var tax = Round(taxable * taxRate);
            nights.Add(new NightPrice(date, rate, nightDiscount, tax, taxable + tax));
        }

        var taxTotal = nights.Sum(n => n.TaxAmount);
        return new PriceBreakdown(nights, subTotal, discount, taxTotal, subTotal - discount + taxTotal);
    }

    /// <summary>Para yuvarlaması: 2 basamak, "yarım yukarı" (banker's rounding değil).</summary>
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>[checkIn, checkOut) aralığındaki geceler: çıkış günü konaklama gecesi değildir.</summary>
    public static IEnumerable<DateOnly> StayDates(DateOnly checkIn, DateOnly checkOut)
    {
        for (var d = checkIn; d < checkOut; d = d.AddDays(1))
            yield return d;
    }
}
