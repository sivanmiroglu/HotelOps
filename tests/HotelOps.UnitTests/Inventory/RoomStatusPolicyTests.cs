using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Features.Rooms;
using HotelOps.Domain.Common;
using HotelOps.Domain.Enums;
using NSubstitute;

namespace HotelOps.UnitTests.Inventory;

public sealed class RoomStatusPolicyTests
{
    private static ICurrentUser UserWithRole(string role)
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsInRole(Arg.Any<string>()).Returns(call => call.Arg<string>() == role);
        return user;
    }

    [Theory]
    [InlineData(RoomStatus.Occupied)]
    [InlineData(RoomStatus.Dirty)]
    public void Nobody_can_set_check_in_out_statuses_manually(RoomStatus target)
    {
        RoomStatusPolicy.CanChange(UserWithRole(Roles.Admin), RoomStatus.Ready, target).Should().BeFalse();
    }

    [Fact]
    public void Housekeeping_can_clean_but_not_close_room()
    {
        var hk = UserWithRole(Roles.HousekeepingStaff);

        RoomStatusPolicy.CanChange(hk, RoomStatus.Dirty, RoomStatus.Cleaning).Should().BeTrue();
        RoomStatusPolicy.CanChange(hk, RoomStatus.Cleaning, RoomStatus.Ready).Should().BeTrue();
        RoomStatusPolicy.CanChange(hk, RoomStatus.Ready, RoomStatus.OutOfService).Should().BeFalse();
    }

    [Fact]
    public void Maintenance_can_close_and_reopen_room_but_not_clean()
    {
        var mt = UserWithRole(Roles.MaintenanceStaff);

        RoomStatusPolicy.CanChange(mt, RoomStatus.Ready, RoomStatus.OutOfService).Should().BeTrue();
        RoomStatusPolicy.CanChange(mt, RoomStatus.OutOfService, RoomStatus.Maintenance).Should().BeTrue();
        RoomStatusPolicy.CanChange(mt, RoomStatus.Maintenance, RoomStatus.Ready).Should().BeTrue();
        RoomStatusPolicy.CanChange(mt, RoomStatus.Cleaning, RoomStatus.Ready).Should().BeFalse();
    }

    [Fact]
    public void Receptionist_cannot_change_room_status_manually()
    {
        RoomStatusPolicy.CanChange(UserWithRole(Roles.Receptionist), RoomStatus.Dirty, RoomStatus.Cleaning).Should().BeFalse();
    }
}
