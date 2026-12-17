using HotelOps.Domain.Entities;
using HotelOps.Domain.Pricing;

namespace HotelOps.UnitTests.Pricing;

public sealed class PriceCalculatorTests
{
    private static readonly DateOnly Oct10 = new(2026, 10, 10);

    [Fact]
    public void Doc_example_three_nights_with_different_prices_sum_to_9750()
    {
        // Doküman FR-014: 10 Ekim 3000, 11 Ekim 3250, 12 Ekim 3500 -> 9750
        var result = PriceCalculator.Calculate([(Oct10, 3000m), (Oct10.AddDays(1), 3250m), (Oct10.AddDays(2), 3500m)], 0m, 0m);

        result.SubTotal.Should().Be(9750m);
        result.NightCount.Should().Be(3);
    }

    [Fact]
    public void Doc_example_tax_is_applied_after_discount()
    {
        // Doküman FR-015: SubTotal 10.000, Discount 1.000, Tax %10 -> 900, GrandTotal 9.900
        var result = PriceCalculator.Calculate([(Oct10, 5000m), (Oct10.AddDays(1), 5000m)], 1000m, 0.10m);

        result.SubTotal.Should().Be(10000m);
        result.DiscountTotal.Should().Be(1000m);
        result.TaxTotal.Should().Be(900m);
        result.GrandTotal.Should().Be(9900m);
    }

    [Fact]
    public void Night_totals_always_add_up_to_grand_total_even_with_rounding()
    {
        var result = PriceCalculator.Calculate([(Oct10, 1000m), (Oct10.AddDays(1), 1000m), (Oct10.AddDays(2), 1000m)], 100m, 0.18m);

        result.Nights.Sum(n => n.DiscountAmount).Should().Be(100m);
        result.Nights.Sum(n => n.NetAmount).Should().Be(result.GrandTotal);
    }

    [Fact]
    public void Discount_larger_than_subtotal_is_rejected()
    {
        var act = () => PriceCalculator.Calculate([(Oct10, 100m)], 150m, 0.1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Stay_dates_exclude_check_out_day()
    {
        PriceCalculator.StayDates(Oct10, Oct10.AddDays(3)).Should().Equal(Oct10, Oct10.AddDays(1), Oct10.AddDays(2));
    }

    [Theory]
    [InlineData(true, 5, 0)]      // ücretsiz iptal süresi içinde
    [InlineData(true, 1, 500)]    // geç iptal: %50
    [InlineData(false, 30, 1000)] // iade edilemez: tamamı
    public void Cancellation_fee_follows_rate_plan_policy(bool refundable, int daysBefore, decimal expectedFee)
    {
        var plan = new RatePlan { IsRefundable = refundable, FreeCancellationDays = 2, LateCancellationFeePercent = 0.5m };

        plan.CalculateCancellationFee(1000m, daysBefore).Should().Be(expectedFee);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void Stay_length_rules(int nights, bool allowed)
    {
        new RatePlan { MinimumStay = 2, MaximumStay = 7 }.IsStayLengthAllowed(nights).Should().Be(allowed);
    }
}
