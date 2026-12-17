using System.Net;
using HotelOps.Application.Features.FrontDesk;
using HotelOps.Application.Features.Guests;
using HotelOps.Application.Features.Rates;
using HotelOps.Application.Features.Reservations;
using HotelOps.Application.Features.Rooms;
using HotelOps.Domain.Enums;
using HotelOps.IntegrationTests.Infrastructure;
using static HotelOps.IntegrationTests.Inventory.InventoryTestHelpers;

namespace HotelOps.IntegrationTests.FrontDesk;

public sealed class FrontDeskTests(HotelOpsApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Otelin saat diliminde "bugün" (check-in sadece konaklama tarihlerinde yapılabilir).
    private static DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")).DateTime);

    private async Task<(HttpClient Manager, HttpClient Reception, long RoomId, ReservationDto Reservation)> ArrangeConfirmedStayAsync(bool withIdentity = true)
    {
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var reception = await factory.CreateClient().AsUserAsync(TestUsers.Reception, Ct);
        var hotelId = await GetHotelIdAsync(admin, "IST01", Ct);
        var type = await CreateRoomTypeAsync(manager, hotelId, Ct);
        var room = await CreateRoomAsync(manager, hotelId, type.Id, Ct);
        var plan = (await (await manager.PostJsonAsync("/api/v1/rate-plans",
            new RatePlanRequest(hotelId, "Deposit plan", UniqueCode("D"), null, null, true, 1, 0.5m, 0.3m, 1, null), Ct)).Content.ReadAsync<RatePlanDto>(Ct))!;
        var guest = (await (await reception.PostJsonAsync("/api/v1/guests", new GuestRequest("Front", "Desk", null, null,
            withIdentity ? IdentityType.Passport : null, withIdentity ? "P1234567" : null, null, null, null, null), Ct)).Content.ReadAsync<GuestDto>(Ct))!;

        var reservation = (await (await reception.PostJsonAsync("/api/v1/reservations",
            new CreateReservationRequest(guest.Id, type.Id, plan.Id, Today, Today.AddDays(2), 2, 0, 0m, null, null, room.Id, Confirm: true), Ct))
            .Content.ReadAsync<ReservationDto>(Ct))!;
        return (manager, reception, room.Id, reservation);
    }

    [Fact]
    public async Task Full_stay_deposit_check_in_charges_payment_check_out_and_invoice()
    {
        var (manager, reception, roomId, r) = await ArrangeConfirmedStayAsync();
        r.GrandTotal.Should().Be(2200m);
        var url = $"/api/v1/reservations/{r.Id}";

        // Depozito (%30 = 660) ödenmeden check-in yok.
        (await reception.PostJsonAsync($"{url}/check-in", new CheckInRequest(), Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Sahte POS "FAIL" referansını reddeder; başarısız kayıt folio'da kalır ama bakiyeyi etkilemez.
        (await reception.PostJsonAsync($"{url}/payments", new PaymentRequest(660m, PaymentMethod.CreditCard, "FAIL"), Ct))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var folio = (await (await reception.PostJsonAsync($"{url}/payments", new PaymentRequest(660m, PaymentMethod.CreditCard, "OK"), Ct)).Content.ReadAsync<FolioDto>(Ct))!;
        folio.Payments.Select(p => p.Status).Should().Equal(PaymentStatus.Failed, PaymentStatus.Completed);
        folio.Paid.Should().Be(660m);

        (await reception.PostJsonAsync($"{url}/check-in", new CheckInRequest(), Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await reception.GetJsonAsync<RoomDto>($"/api/v1/rooms/{roomId}", Ct))!.Status.Should().Be(RoomStatus.Occupied);

        folio = (await (await reception.PostJsonAsync($"{url}/charges", new AddChargeRequest(ChargeCategory.Minibar, "Water", 2, 50m), Ct)).Content.ReadAsync<FolioDto>(Ct))!;
        folio.ChargesTotal.Should().Be(110m); // 100 + %10 vergi
        folio.Balance.Should().Be(1650m);     // 2200 + 110 − 660

        (await reception.PostAsync($"{url}/check-out", null, Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest); // bakiye var
        (await reception.PostJsonAsync($"{url}/payments", new PaymentRequest(5000m, PaymentMethod.Cash), Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await reception.PostJsonAsync($"{url}/payments", new PaymentRequest(1650m, PaymentMethod.Cash), Ct)).EnsureSuccessStatusCode();

        var checkout = await reception.PostAsync($"{url}/check-out", null, Ct);
        checkout.StatusCode.Should().Be(HttpStatusCode.OK);
        var invoice = (await checkout.Content.ReadAsync<InvoiceDto>(Ct))!;
        invoice.InvoiceNumber.Should().MatchRegex(@"^INV-\d{4}-\d{6}$");
        invoice.GrandTotal.Should().Be(2310m);
        invoice.PaidAmount.Should().Be(2310m);
        invoice.Lines.Should().HaveCount(3); // 2 gece + minibar

        (await reception.GetJsonAsync<RoomDto>($"/api/v1/rooms/{roomId}", Ct))!.Status.Should().Be(RoomStatus.Dirty);
        var rack = await reception.GetJsonAsync<List<RoomRackItemDto>>("/api/v1/front-desk/room-rack", Ct);
        rack!.Single(x => x.RoomId == roomId).CurrentReservationId.Should().BeNull();

        // İade sadece yönetim.
        var cardPayment = folio.Payments.Single(p => p.Status == PaymentStatus.Completed);
        (await reception.PostJsonAsync($"{url}/payments/{cardPayment.Id}/refund", new RefundRequest(100m, "Goodwill"), Ct))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var refunded = (await (await manager.PostJsonAsync($"{url}/payments/{cardPayment.Id}/refund", new RefundRequest(100m, "Goodwill"), Ct)).Content.ReadAsync<FolioDto>(Ct))!;
        refunded.Payments.Single(p => p.Id == cardPayment.Id).Status.Should().Be(PaymentStatus.PartiallyRefunded);
        (await manager.PostJsonAsync($"{url}/payments/{cardPayment.Id}/refund", new RefundRequest(600m, "Too much"), Ct))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Check_in_requires_identity_and_is_hotel_scoped()
    {
        var (_, reception, _, r) = await ArrangeConfirmedStayAsync(withIdentity: false);
        (await reception.PostJsonAsync($"/api/v1/reservations/{r.Id}/payments", new PaymentRequest(660m, PaymentMethod.Cash), Ct)).EnsureSuccessStatusCode();

        var response = await reception.PostJsonAsync($"/api/v1/reservations/{r.Id}/check-in", new CheckInRequest(), Ct);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("identity");

        var antalya = await factory.CreateClient().AsUserAsync(TestUsers.ReceptionAntalya, Ct);
        (await antalya.PostJsonAsync($"/api/v1/reservations/{r.Id}/check-in", new CheckInRequest(), Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await antalya.GetAsync($"/api/v1/reservations/{r.Id}/folio", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Summary_lists_todays_arrivals()
    {
        var (_, reception, _, r) = await ArrangeConfirmedStayAsync();
        var summary = await reception.GetJsonAsync<FrontDeskSummaryDto>("/api/v1/front-desk/summary", Ct);
        summary!.Arrivals.Should().Contain(a => a.Id == r.Id);
    }
}
