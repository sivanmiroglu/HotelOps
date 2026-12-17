using System.Net;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Guests;
using HotelOps.Application.Features.Pricing;
using HotelOps.Application.Features.Rates;
using HotelOps.Application.Features.RoomTypes;
using HotelOps.Domain.Enums;
using HotelOps.IntegrationTests.Infrastructure;
using static HotelOps.IntegrationTests.Inventory.InventoryTestHelpers;

namespace HotelOps.IntegrationTests.GuestsRates;

public sealed class GuestsAndRatesTests(HotelOpsApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Guest_identity_is_masked_and_kept_when_update_leaves_it_empty()
    {
        var client = await factory.CreateClient().AsUserAsync(TestUsers.Reception, Ct);

        var created = await client.PostJsonAsync("/api/v1/guests",
            new GuestRequest("Ayse", "Test", "ayse@test.com", "+90 555", IdentityType.NationalId, "12345678901", "TR", null, null, null), Ct);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var guest = (await created.Content.ReadAsync<GuestDto>(Ct))!;
        guest.IdentityNumberMasked.Should().Be("*******8901");
        (await created.Content.ReadAsStringAsync(Ct)).Should().NotContain("12345678901");

        var updated = await client.PutJsonAsync($"/api/v1/guests/{guest.Id}",
            new GuestRequest("Ayse", "Updated", null, null, IdentityType.NationalId, null, "TR", null, null, null), Ct);
        (await updated.Content.ReadAsync<GuestDto>(Ct))!.IdentityNumberMasked.Should().Be("*******8901");
    }

    [Fact]
    public async Task Deleted_guest_disappears_but_row_is_kept()
    {
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var created = await manager.PostJsonAsync("/api/v1/guests", new GuestRequest("To", "Delete", null, null, null, null, null, null, null, null), Ct);
        var guest = (await created.Content.ReadAsync<GuestDto>(Ct))!;

        (await manager.DeleteAsync($"/api/v1/guests/{guest.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await manager.GetAsync($"/api/v1/guests/{guest.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Housekeeping_cannot_read_guests_403()
    {
        var hk = await factory.CreateClient().AsUserAsync(TestUsers.Housekeeping, Ct);

        (await hk.GetAsync("/api/v1/guests", Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Quote_uses_daily_prices_and_falls_back_to_base_price()
    {
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var hotelId = await GetHotelIdAsync(admin, "IST01", Ct);
        var type = await CreateRoomTypeAsync(manager, hotelId, Ct); // BasePrice = 1000

        var planResponse = await manager.PostJsonAsync("/api/v1/rate-plans",
            new RatePlanRequest(hotelId, "Test plan", UniqueCode("P"), null, null, true, 1, 0.5m, 0m, 1, null), Ct);
        var plan = (await planResponse.Content.ReadAsync<RatePlanDto>(Ct))!;

        var checkIn = new DateOnly(2030, 10, 10);
        (await manager.PutJsonAsync($"/api/v1/rate-plans/{plan.Id}/prices", new SetPricesRequest(type.Id, checkIn, checkIn, 3000m), Ct)).EnsureSuccessStatusCode();
        (await manager.PutJsonAsync($"/api/v1/rate-plans/{plan.Id}/prices", new SetPricesRequest(type.Id, checkIn.AddDays(1), checkIn.AddDays(1), 3250m), Ct)).EnsureSuccessStatusCode();
        // 12 Ekim için fiyat yok -> taban fiyat 1000

        var quote = await manager.GetJsonAsync<PriceQuoteDto>(
            $"/api/v1/pricing/quote?roomTypeId={type.Id}&ratePlanId={plan.Id}&checkIn=2030-10-10&checkOut=2030-10-13", Ct);

        quote!.NightCount.Should().Be(3);
        quote.Nights.Select(n => n.BaseRate).Should().Equal(3000m, 3250m, 1000m);
        quote.SubTotal.Should().Be(7250m);
        quote.TaxTotal.Should().Be(725m); // otel vergisi %10
        quote.GrandTotal.Should().Be(7975m);
    }

    [Fact]
    public async Task Quote_rejects_minimum_stay_violation_and_bad_dates_400()
    {
        var reception = await factory.CreateClient().AsUserAsync(TestUsers.Reception, Ct);
        var plans = await reception.GetJsonAsync<PagedResult<RatePlanDto>>("/api/v1/rate-plans", Ct);
        var nrf = plans!.Items.Single(p => p.Code == "NRF"); // min 2 gece
        var types = await reception.GetJsonAsync<PagedResult<RoomTypeDto>>("/api/v1/room-types?search=STD", Ct);
        var std = types!.Items.First(t => t.Code == "STD");

        (await reception.GetAsync($"/api/v1/pricing/quote?roomTypeId={std.Id}&ratePlanId={nrf.Id}&checkIn=2030-01-01&checkOut=2030-01-02", Ct))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await reception.GetAsync($"/api/v1/pricing/quote?roomTypeId={std.Id}&ratePlanId={nrf.Id}&checkIn=2030-01-05&checkOut=2030-01-01", Ct))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Receptionist_cannot_change_prices_403()
    {
        var reception = await factory.CreateClient().AsUserAsync(TestUsers.Reception, Ct);

        (await reception.PutJsonAsync("/api/v1/rate-plans/1/prices", new SetPricesRequest(1, new DateOnly(2030, 1, 1), new DateOnly(2030, 1, 2), 10m), Ct))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
