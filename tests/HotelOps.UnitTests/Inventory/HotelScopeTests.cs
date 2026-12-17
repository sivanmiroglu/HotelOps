using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Security;
using HotelOps.Domain.Common;
using NSubstitute;

namespace HotelOps.UnitTests.Inventory;

/// <summary>UT-010 temeli: yetkisiz otel kullanıcısı başka otelin verisine erişemez.</summary>
public sealed class HotelScopeTests
{
    private static ICurrentUser User(string role, long? hotelId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.HotelId.Returns(hotelId);
        user.IsInRole(Arg.Any<string>()).Returns(call => call.Arg<string>() == role);
        return user;
    }

    private sealed record Item(long HotelId) : IHotelScoped;

    [Fact]
    public void Admin_can_filter_any_hotel_or_all()
    {
        var admin = User(Roles.Admin, hotelId: null);

        admin.ResolveHotelFilter(5).Should().Be(5);
        admin.ResolveHotelFilter(null).Should().BeNull();
    }

    [Fact]
    public void Staff_filter_defaults_to_own_hotel()
    {
        User(Roles.Receptionist, hotelId: 1).ResolveHotelFilter(null).Should().Be(1);
    }

    [Fact]
    public void Staff_requesting_other_hotel_gets_forbidden()
    {
        var act = () => User(Roles.Receptionist, hotelId: 1).ResolveHotelFilter(2);

        act.Should().Throw<ForbiddenException>();
    }

    [Fact]
    public void VisibleTo_hides_other_hotels_rows()
    {
        var rows = new[] { new Item(1), new Item(2), new Item(1) }.AsQueryable();

        rows.VisibleTo(User(Roles.HotelManager, hotelId: 1)).Should().HaveCount(2).And.OnlyContain(i => i.HotelId == 1);
        rows.VisibleTo(User(Roles.Admin, hotelId: null)).Should().HaveCount(3);
    }

    [Fact]
    public void User_without_hotel_sees_nothing()
    {
        var rows = new[] { new Item(1) }.AsQueryable();

        rows.VisibleTo(User(Roles.Receptionist, hotelId: null)).Should().BeEmpty();
    }
}
