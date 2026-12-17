using System.Net;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Audit;
using HotelOps.Application.Features.Guests;
using HotelOps.Application.Features.Rates;
using HotelOps.Application.Features.Reservations;
using HotelOps.Domain.Enums;
using HotelOps.IntegrationTests.Infrastructure;
using static HotelOps.IntegrationTests.Inventory.InventoryTestHelpers;

namespace HotelOps.IntegrationTests.Reservations;

public sealed class ReservationTests(HotelOpsApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2031, 3, 10);

    /// <summary>Kendi otel verisi: 'rooms' adet odalı yeni bir oda tipi, bir plan ve bir misafir.</summary>
    private async Task<(HttpClient Manager, HttpClient Reception, long HotelId, long TypeId, long PlanId, long GuestId, List<long> RoomIds)> ArrangeAsync(
        int rooms, bool refundable = true)
    {
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var reception = await factory.CreateClient().AsUserAsync(TestUsers.Reception, Ct);
        var hotelId = await GetHotelIdAsync(admin, "IST01", Ct);
        var type = await CreateRoomTypeAsync(manager, hotelId, Ct);
        var roomIds = new List<long>();
        for (var i = 0; i < rooms; i++)
            roomIds.Add((await CreateRoomAsync(manager, hotelId, type.Id, Ct)).Id);

        var plan = (await (await manager.PostJsonAsync("/api/v1/rate-plans",
            new RatePlanRequest(hotelId, "Plan", UniqueCode("P"), null, null, refundable, 3, 0.5m, 0.3m, 1, null), Ct)).Content.ReadAsync<RatePlanDto>(Ct))!;
        var guest = (await (await reception.PostJsonAsync("/api/v1/guests",
            new GuestRequest("Res", "Guest", null, null, null, null, null, null, null, null), Ct)).Content.ReadAsync<GuestDto>(Ct))!;
        return (manager, reception, hotelId, type.Id, plan.Id, guest.Id, roomIds);
    }

    private static Task<HttpResponseMessage> BookAsync(HttpClient client, long guestId, long typeId, long planId, DateOnly checkIn, int nights,
        decimal discount = 0m, long? roomId = null, bool confirm = false) =>
        client.PostJsonAsync("/api/v1/reservations",
            new CreateReservationRequest(guestId, typeId, planId, checkIn, checkIn.AddDays(nights), 2, 0, discount, null, null, roomId, confirm), Ct);

    [Fact]
    public async Task Concurrent_bookings_for_the_last_room_never_overbook()
    {
        var a = await ArrangeAsync(rooms: 1);

        // 6 resepsiyon aynı anda son odayı satmaya çalışıyor.
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day, 2)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(5);
    }

    [Fact]
    public async Task Check_out_day_can_be_sold_again_and_availability_reflects_bookings()
    {
        var a = await ArrangeAsync(rooms: 1);

        (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day, 2)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day.AddDays(1), 1)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day.AddDays(2), 2)).StatusCode.Should().Be(HttpStatusCode.Created);

        var availability = await a.Reception.GetJsonAsync<List<AvailabilityDto>>(
            $"/api/v1/availability?checkIn={Day:yyyy-MM-dd}&checkOut={Day.AddDays(1):yyyy-MM-dd}&adults=2", Ct);
        var item = availability!.Single(x => x.RoomTypeId == a.TypeId);
        item.TotalRooms.Should().Be(1);
        item.AvailableRooms.Should().Be(0);
        item.Rates.Should().Contain(r => r.RatePlanId == a.PlanId && r.GrandTotal == 1100m);
    }

    [Fact]
    public async Task Reservation_keeps_price_snapshot_when_rate_changes_later()
    {
        var a = await ArrangeAsync(rooms: 1);
        var created = (await (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day, 2)).Content.ReadAsync<ReservationDto>(Ct))!;

        created.ReservationNumber.Should().MatchRegex(@"^RSV-2031-\d{6}$");
        created.Status.Should().Be(ReservationStatus.Pending);
        created.Nights.Should().HaveCount(2);
        created.GrandTotal.Should().Be(2200m);       // 2 × 1000 + %10 vergi
        created.RequiredDeposit.Should().Be(660m);   // %30

        (await a.Manager.PutJsonAsync($"/api/v1/rate-plans/{a.PlanId}/prices", new SetPricesRequest(a.TypeId, Day, Day.AddDays(1), 5000m), Ct))
            .EnsureSuccessStatusCode();

        (await a.Reception.GetJsonAsync<ReservationDto>($"/api/v1/reservations/{created.Id}", Ct))!.GrandTotal.Should().Be(2200m);
    }

    [Fact]
    public async Task Cancellation_fee_follows_policy_and_releases_inventory()
    {
        var a = await ArrangeAsync(rooms: 1, refundable: false);
        var created = (await (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day, 1, confirm: true)).Content.ReadAsync<ReservationDto>(Ct))!;

        var cancelled = await a.Reception.PostJsonAsync($"/api/v1/reservations/{created.Id}/cancel", new CancelReservationRequest("Guest request"), Ct);
        var dto = (await cancelled.Content.ReadAsync<ReservationDto>(Ct))!;
        dto.Status.Should().Be(ReservationStatus.Cancelled);
        dto.CancellationFee.Should().Be(dto.GrandTotal); // iade edilemez plan

        (await a.Reception.PostJsonAsync($"/api/v1/reservations/{created.Id}/cancel", new CancelReservationRequest("again"), Ct))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day, 1)).StatusCode.Should().Be(HttpStatusCode.Created);

        var logs = await a.Manager.GetJsonAsync<PagedResult<AuditLogDto>>($"/api/v1/audit-logs?entityName=Reservation&entityId={created.Id}", Ct);
        logs!.Items.Select(l => l.Action).Should().Contain(["Created", "Cancelled"]);
    }

    [Fact]
    public async Task Room_cannot_be_assigned_to_two_overlapping_reservations()
    {
        var a = await ArrangeAsync(rooms: 2);
        var first = (await (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day, 3, roomId: a.RoomIds[0])).Content.ReadAsync<ReservationDto>(Ct))!;
        first.RoomId.Should().Be(a.RoomIds[0]);
        var second = (await (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day.AddDays(1), 1)).Content.ReadAsync<ReservationDto>(Ct))!;

        var assignable = await a.Reception.GetJsonAsync<List<AssignableRoomDto>>($"/api/v1/reservations/{second.Id}/assignable-rooms", Ct);
        assignable!.Select(r => r.Id).Should().Equal(a.RoomIds[1]);

        (await a.Reception.PostJsonAsync($"/api/v1/reservations/{second.Id}/assign-room", new AssignRoomRequest(a.RoomIds[0]), Ct))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await a.Reception.PostJsonAsync($"/api/v1/reservations/{second.Id}/assign-room", new AssignRoomRequest(a.RoomIds[1]), Ct))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Business_rules_return_400_and_403()
    {
        var a = await ArrangeAsync(rooms: 1);

        (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, new DateOnly(2020, 1, 1), 1)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day, 1, discount: 100m)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await a.Reception.PostJsonAsync("/api/v1/reservations",
            new CreateReservationRequest(a.GuestId, a.TypeId, a.PlanId, Day, Day.AddDays(1), Adults: 5), Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var created = (await (await BookAsync(a.Manager, a.GuestId, a.TypeId, a.PlanId, Day, 1, discount: 100m, confirm: true)).Content.ReadAsync<ReservationDto>(Ct))!;
        created.DiscountTotal.Should().Be(100m);
        (await a.Reception.PostAsync($"/api/v1/reservations/{created.Id}/no-show", null, Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var otherHotel = await factory.CreateClient().AsUserAsync(TestUsers.ReceptionAntalya, Ct);
        (await otherHotel.GetAsync($"/api/v1/reservations/{created.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_reprices_and_rejects_stale_row_version()
    {
        var a = await ArrangeAsync(rooms: 1);
        var created = (await (await BookAsync(a.Reception, a.GuestId, a.TypeId, a.PlanId, Day, 1)).Content.ReadAsync<ReservationDto>(Ct))!;

        var update = new UpdateReservationRequest(a.TypeId, a.PlanId, Day, Day.AddDays(3), 2, 0, 0m, "Late arrival", null, created.RowVersion);
        var updated = (await (await a.Reception.PutJsonAsync($"/api/v1/reservations/{created.Id}", update, Ct)).Content.ReadAsync<ReservationDto>(Ct))!;
        updated.NightCount.Should().Be(3);
        updated.GrandTotal.Should().Be(3300m);

        (await a.Reception.PutJsonAsync($"/api/v1/reservations/{created.Id}", update, Ct)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
}
