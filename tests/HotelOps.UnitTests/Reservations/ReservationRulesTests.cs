using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;
using HotelOps.Domain.Exceptions;
using HotelOps.Domain.Pricing;

namespace HotelOps.UnitTests.Reservations;

public sealed class ReservationRulesTests
{
    private static readonly DateOnly D = new(2031, 1, 10);
    private static readonly DateTime Now = new(2031, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(10, 12, 12, 14, false)] // çıkış günü = diğerinin giriş günü → çakışma yok
    [InlineData(10, 12, 11, 13, true)]
    [InlineData(10, 15, 11, 12, true)]
    [InlineData(12, 14, 10, 12, false)]
    public void Overlap_uses_half_open_date_ranges(int aIn, int aOut, int bIn, int bOut, bool expected)
    {
        DateOnly Day(int d) => new(2031, 1, d);
        Reservation.Overlaps(Day(aIn), Day(aOut), Day(bIn), Day(bOut)).Should().Be(expected);
    }

    [Fact]
    public void Happy_path_pending_confirmed_checked_in_checked_out()
    {
        var r = new Reservation { RoomId = 1 };
        r.Confirm(Now);
        r.CheckIn(Now);
        r.CheckOut(Now);
        r.Status.Should().Be(ReservationStatus.CheckedOut);
    }

    [Fact]
    public void Check_in_requires_room_and_confirmation()
    {
        var r = new Reservation();
        r.Confirm(Now);
        FluentActions.Invoking(() => r.CheckIn(Now)).Should().Throw<DomainException>();

        var pending = new Reservation { RoomId = 1 };
        FluentActions.Invoking(() => pending.CheckIn(Now)).Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Cancelled_reservation_is_final_and_releases_room()
    {
        var r = new Reservation { RoomId = 5 };
        r.Cancel("guest", 100m, Now);

        r.RoomId.Should().BeNull();
        r.CancellationFee.Should().Be(100m);
        FluentActions.Invoking(() => r.Confirm(Now)).Should().Throw<InvalidStateTransitionException>();
        FluentActions.Invoking(() => r.Cancel("x", 0, Now)).Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void No_show_only_from_confirmed()
    {
        FluentActions.Invoking(() => new Reservation().MarkNoShow(0, Now)).Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Apply_price_stores_night_snapshot()
    {
        var r = new Reservation();
        r.ApplyPrice(PriceCalculator.Calculate([(D, 3000m), (D.AddDays(1), 3250m), (D.AddDays(2), 3500m)], 0m, 0.1m));

        r.Nights.Should().HaveCount(3);
        r.SubTotal.Should().Be(9750m);
        r.GrandTotal.Should().Be(10725m);
    }
}
