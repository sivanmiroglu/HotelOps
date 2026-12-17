using System.Net;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Rooms;
using HotelOps.Domain.Enums;
using HotelOps.IntegrationTests.Infrastructure;
using static HotelOps.IntegrationTests.Inventory.InventoryTestHelpers;

namespace HotelOps.IntegrationTests.Inventory;

public sealed class RoomEndpointsTests(HotelOpsApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Manager, long HotelId, long RoomTypeId)> ArrangeAsync()
    {
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var hotelId = await GetHotelIdAsync(admin, "IST01", Ct);
        var type = await CreateRoomTypeAsync(manager, hotelId, Ct);
        return (manager, hotelId, type.Id);
    }

    [Fact]
    public async Task New_room_starts_as_Ready()
    {
        var (manager, hotelId, typeId) = await ArrangeAsync();

        var room = await CreateRoomAsync(manager, hotelId, typeId, Ct);

        room.Status.Should().Be(RoomStatus.Ready);
        room.RowVersion.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Duplicate_room_number_in_same_hotel_returns_409()
    {
        var (manager, hotelId, typeId) = await ArrangeAsync();

        // Seed: İstanbul'da 101 numaralı oda zaten var (BR-ROOM-001).
        var response = await manager.PostJsonAsync("/api/v1/rooms", new CreateRoomRequest(hotelId, typeId, "101", "1", null), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Room_of_another_hotel_is_not_visible_404()
    {
        var (manager, hotelId, typeId) = await ArrangeAsync();
        var room = await CreateRoomAsync(manager, hotelId, typeId, Ct);
        var antalyaReception = await factory.CreateClient().AsUserAsync(TestUsers.ReceptionAntalya, Ct);

        var response = await antalyaReception.GetAsync($"/api/v1/rooms/{room.Id}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Maintenance_flow_Ready_OutOfService_Maintenance_Ready()
    {
        var (manager, hotelId, typeId) = await ArrangeAsync();
        var room = await CreateRoomAsync(manager, hotelId, typeId, Ct);
        var maintenance = await factory.CreateClient().AsUserAsync(TestUsers.Maintenance, Ct);

        foreach (var next in new[] { RoomStatus.OutOfService, RoomStatus.Maintenance, RoomStatus.Ready })
        {
            var response = await maintenance.PatchJsonAsync($"/api/v1/rooms/{room.Id}/status", new ChangeRoomStatusRequest(next), Ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"transition to {next} should be allowed");
            (await response.Content.ReadAsync<RoomDto>(Ct))!.Status.Should().Be(next);
        }
    }

    [Fact]
    public async Task Invalid_transition_returns_409()
    {
        var (manager, hotelId, typeId) = await ArrangeAsync();
        var room = await CreateRoomAsync(manager, hotelId, typeId, Ct);

        // Ready -> Cleaning durum makinesinde yok.
        var response = await manager.PatchJsonAsync($"/api/v1/rooms/{room.Id}/status", new ChangeRoomStatusRequest(RoomStatus.Cleaning), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Occupied_cannot_be_set_manually_400()
    {
        var (manager, hotelId, typeId) = await ArrangeAsync();
        var room = await CreateRoomAsync(manager, hotelId, typeId, Ct);

        var response = await manager.PatchJsonAsync($"/api/v1/rooms/{room.Id}/status", new ChangeRoomStatusRequest(RoomStatus.Occupied), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Housekeeping_cannot_put_room_out_of_service_403()
    {
        var (manager, hotelId, typeId) = await ArrangeAsync();
        var room = await CreateRoomAsync(manager, hotelId, typeId, Ct);
        var housekeeping = await factory.CreateClient().AsUserAsync(TestUsers.Housekeeping, Ct);

        var response = await housekeeping.PatchJsonAsync($"/api/v1/rooms/{room.Id}/status", new ChangeRoomStatusRequest(RoomStatus.OutOfService), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Update_with_stale_row_version_returns_409()
    {
        var (manager, hotelId, typeId) = await ArrangeAsync();
        var room = await CreateRoomAsync(manager, hotelId, typeId, Ct);
        var staleRowVersion = room.RowVersion;

        // İlk kullanıcı günceller -> RowVersion değişir.
        var first = await manager.PutJsonAsync($"/api/v1/rooms/{room.Id}",
            new UpdateRoomRequest(typeId, room.RoomNumber, "9", true, "first edit", staleRowVersion), Ct);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        // İkinci kullanıcı eski RowVersion ile günceller -> 409, ilk değişiklik ezilmez.
        var second = await manager.PutJsonAsync($"/api/v1/rooms/{room.Id}",
            new UpdateRoomRequest(typeId, room.RoomNumber, "9", true, "second edit", staleRowVersion), Ct);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var current = await manager.GetJsonAsync<RoomDto>($"/api/v1/rooms/{room.Id}", Ct);
        current!.Notes.Should().Be("first edit");
    }

    [Fact]
    public async Task List_supports_status_filter_and_pagination()
    {
        var reception = await factory.CreateClient().AsUserAsync(TestUsers.Reception, Ct);

        var page = await reception.GetJsonAsync<PagedResult<RoomDto>>("/api/v1/rooms?status=Ready&pageSize=2&pageNumber=1", Ct);

        page!.Items.Should().HaveCountLessThanOrEqualTo(2).And.OnlyContain(r => r.Status == RoomStatus.Ready);
        page.TotalCount.Should().BeGreaterThanOrEqualTo(page.Items.Count);
        page.PageSize.Should().Be(2);
    }
}
