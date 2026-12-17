using System.Net;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.RoomTypes;
using HotelOps.IntegrationTests.Infrastructure;
using static HotelOps.IntegrationTests.Inventory.InventoryTestHelpers;

namespace HotelOps.IntegrationTests.Inventory;

public sealed class RoomTypeEndpointsTests(HotelOpsApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Manager_creates_room_type_and_gets_201_with_location()
    {
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var istanbulId = await GetHotelIdAsync(admin, "IST01", Ct);

        var response = await manager.PostJsonAsync("/api/v1/room-types", new CreateRoomTypeRequest(
            istanbulId, "Family Room", UniqueCode("F"), "Big room", 4, 4, 3, "2 Double", 5500m), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();
        var body = await response.Content.ReadAsync<RoomTypeDto>(Ct);
        body!.HotelId.Should().Be(istanbulId);
        body.BasePrice.Should().Be(5500m);
    }

    [Fact]
    public async Task Duplicate_room_type_code_in_same_hotel_returns_409()
    {
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var istanbulId = await GetHotelIdAsync(admin, "IST01", Ct);

        // Seed verisinde İstanbul için "STD" kodu zaten var.
        var response = await manager.PostJsonAsync("/api/v1/room-types", new CreateRoomTypeRequest(
            istanbulId, "Another Standard", "STD", null, 2, 2, 0, null, 100m), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Invalid_capacity_returns_400()
    {
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var istanbulId = await GetHotelIdAsync(admin, "IST01", Ct);

        var response = await manager.PostJsonAsync("/api/v1/room-types", new CreateRoomTypeRequest(
            istanbulId, "Broken", UniqueCode("B"), null, BaseCapacity: 9, MaxAdults: 2, MaxChildren: 0, null, -1m), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Receptionist_cannot_create_room_type_403()
    {
        var reception = await factory.CreateClient().AsUserAsync(TestUsers.Reception, Ct);

        var response = await reception.PostJsonAsync("/api/v1/room-types", new CreateRoomTypeRequest(
            1, "X", UniqueCode("X"), null, 1, 1, 0, null, 1m), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Manager_cannot_create_room_type_for_another_hotel_403()
    {
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct); // İstanbul müdürü
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var antalyaId = await GetHotelIdAsync(admin, "AYT01", Ct);

        var response = await manager.PostJsonAsync("/api/v1/room-types", new CreateRoomTypeRequest(
            antalyaId, "Sneaky", UniqueCode("S"), null, 1, 1, 0, null, 1m), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Receptionist_only_sees_own_hotel_room_types()
    {
        var reception = await factory.CreateClient().AsUserAsync(TestUsers.ReceptionAntalya, Ct);
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var antalyaId = await GetHotelIdAsync(admin, "AYT01", Ct);

        var list = await reception.GetJsonAsync<PagedResult<RoomTypeDto>>("/api/v1/room-types?pageSize=100", Ct);

        list!.Items.Should().NotBeEmpty().And.OnlyContain(t => t.HotelId == antalyaId);
    }

    [Fact]
    public async Task Room_type_with_active_rooms_cannot_be_deactivated()
    {
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var istanbulId = await GetHotelIdAsync(admin, "IST01", Ct);
        var type = await CreateRoomTypeAsync(manager, istanbulId, Ct);
        await CreateRoomAsync(manager, istanbulId, type.Id, Ct);

        var response = await manager.DeleteAsync($"/api/v1/room-types/{type.Id}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
