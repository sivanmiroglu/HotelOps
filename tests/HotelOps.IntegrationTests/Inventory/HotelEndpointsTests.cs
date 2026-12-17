using System.Net;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Hotels;
using HotelOps.IntegrationTests.Infrastructure;
using static HotelOps.IntegrationTests.Inventory.InventoryTestHelpers;

namespace HotelOps.IntegrationTests.Inventory;

public sealed class HotelEndpointsTests(HotelOpsApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HotelRequest NewHotel(string code) => new(
        "Test Hotel", code, "Address 1", "+90 000", "test@hotelops.local",
        new TimeOnly(14, 0), new TimeOnly(12, 0), "EUR", 0.08m, "Europe/Istanbul");

    [Fact]
    public async Task Admin_creates_updates_and_deactivates_hotel()
    {
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var code = UniqueCode("H");

        var created = await admin.PostJsonAsync("/api/v1/hotels", NewHotel(code), Ct);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var hotel = (await created.Content.ReadAsync<HotelDto>(Ct))!;

        var updated = await admin.PutJsonAsync($"/api/v1/hotels/{hotel.Id}", NewHotel(code) with { Name = "Renamed" }, Ct);
        (await updated.Content.ReadAsync<HotelDto>(Ct))!.Name.Should().Be("Renamed");

        var deleted = await admin.DeleteAsync($"/api/v1/hotels/{hotel.Id}", Ct);
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var after = await admin.GetJsonAsync<HotelDto>($"/api/v1/hotels/{hotel.Id}", Ct);
        after!.IsActive.Should().BeFalse("DELETE only deactivates, it never removes the row");
    }

    [Fact]
    public async Task Manager_cannot_create_hotel_403()
    {
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);

        var response = await manager.PostJsonAsync("/api/v1/hotels", NewHotel(UniqueCode("H")), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Non_admin_sees_only_own_hotel()
    {
        var reception = await factory.CreateClient().AsUserAsync(TestUsers.Reception, Ct);

        var list = await reception.GetJsonAsync<PagedResult<HotelDto>>("/api/v1/hotels", Ct);

        list!.Items.Should().ContainSingle().Which.Code.Should().Be("IST01");
    }

    [Fact]
    public async Task Invalid_currency_and_timezone_return_400()
    {
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);

        var response = await admin.PostJsonAsync("/api/v1/hotels",
            NewHotel(UniqueCode("H")) with { CurrencyCode = "lira", TimeZoneId = "Mars/Olympus" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
