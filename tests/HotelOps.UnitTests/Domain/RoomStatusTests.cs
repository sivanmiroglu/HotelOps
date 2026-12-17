using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;
using HotelOps.Domain.Exceptions;

namespace HotelOps.UnitTests.Domain;

public sealed class RoomStatusTests
{
    /// <summary>Odayı istenen duruma doküman 5.2'deki geçerli yoldan götürür.</summary>
    private static Room RoomIn(RoomStatus status)
    {
        var room = new Room();
        RoomStatus[] path = status switch
        {
            RoomStatus.Ready => [],
            RoomStatus.Occupied => [RoomStatus.Occupied],
            RoomStatus.Dirty => [RoomStatus.Occupied, RoomStatus.Dirty],
            RoomStatus.Cleaning => [RoomStatus.Occupied, RoomStatus.Dirty, RoomStatus.Cleaning],
            RoomStatus.OutOfService => [RoomStatus.OutOfService],
            RoomStatus.Maintenance => [RoomStatus.OutOfService, RoomStatus.Maintenance],
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
        foreach (var step in path)
            room.ChangeStatus(step);
        return room;
    }

    [Fact]
    public void New_room_is_ready()
    {
        new Room().Status.Should().Be(RoomStatus.Ready);
    }

    [Theory]
    [InlineData(RoomStatus.Ready, RoomStatus.Occupied)]
    [InlineData(RoomStatus.Occupied, RoomStatus.Dirty)]
    [InlineData(RoomStatus.Dirty, RoomStatus.Cleaning)]
    [InlineData(RoomStatus.Cleaning, RoomStatus.Ready)]
    [InlineData(RoomStatus.Ready, RoomStatus.OutOfService)]
    [InlineData(RoomStatus.OutOfService, RoomStatus.Maintenance)]
    [InlineData(RoomStatus.Maintenance, RoomStatus.Ready)]
    [InlineData(RoomStatus.Dirty, RoomStatus.OutOfService)]
    public void Allowed_transitions_succeed(RoomStatus from, RoomStatus to)
    {
        var room = RoomIn(from);

        room.ChangeStatus(to);

        room.Status.Should().Be(to);
    }

    [Theory]
    [InlineData(RoomStatus.Dirty, RoomStatus.Ready)]          // BR-HK-002: temizlik olmadan Ready olmaz
    [InlineData(RoomStatus.Dirty, RoomStatus.Occupied)]       // BR-ROOM-003: Dirty oda check-in'e kullanılamaz
    [InlineData(RoomStatus.Occupied, RoomStatus.Ready)]
    [InlineData(RoomStatus.OutOfService, RoomStatus.Occupied)] // BR-ROOM-002
    [InlineData(RoomStatus.Maintenance, RoomStatus.Occupied)]
    [InlineData(RoomStatus.Ready, RoomStatus.Cleaning)]
    public void Forbidden_transitions_throw_and_keep_status(RoomStatus from, RoomStatus to)
    {
        var room = RoomIn(from);

        var act = () => room.ChangeStatus(to);

        act.Should().Throw<InvalidStateTransitionException>();
        room.Status.Should().Be(from);
    }

    [Fact]
    public void Changing_to_same_status_is_a_no_op()
    {
        var room = RoomIn(RoomStatus.Dirty);

        room.Invoking(r => r.ChangeStatus(RoomStatus.Dirty)).Should().NotThrow();
    }

    [Theory]
    [InlineData(RoomStatus.Ready, true)]
    [InlineData(RoomStatus.Dirty, true)]
    [InlineData(RoomStatus.OutOfService, false)]
    [InlineData(RoomStatus.Maintenance, false)]
    public void Out_of_service_rooms_are_not_sellable(RoomStatus status, bool sellable)
    {
        RoomIn(status).IsSellable.Should().Be(sellable);
    }

    [Theory]
    [InlineData(2, 1, true)]
    [InlineData(3, 0, false)] // yetişkin kapasitesi aşıldı (BR-RES-003)
    [InlineData(2, 2, false)] // çocuk kapasitesi aşıldı
    [InlineData(0, 1, false)] // en az 1 yetişkin
    public void RoomType_capacity_check(int adults, int children, bool expected)
    {
        var type = new RoomType { MaxAdults = 2, MaxChildren = 1 };

        type.CanAccommodate(adults, children).Should().Be(expected);
    }
}
