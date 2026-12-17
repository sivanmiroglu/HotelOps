using System.Net;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Guests;
using HotelOps.Application.Features.Hotels;
using HotelOps.Application.Features.Operations;
using HotelOps.Application.Features.Rates;
using HotelOps.Application.Features.Reports;
using HotelOps.Application.Features.Reservations;
using HotelOps.Application.Features.Rooms;
using HotelOps.Domain.Enums;
using HotelOps.IntegrationTests.Infrastructure;
using static HotelOps.IntegrationTests.Inventory.InventoryTestHelpers;

namespace HotelOps.IntegrationTests.Operations;

public sealed class OperationsAndReportsTests(HotelOpsApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Performance_report_calculates_occupancy_adr_revpar_and_cancellation_rate()
    {
        // Sayıların başka testlerden etkilenmemesi için ayrı bir otel.
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var code = UniqueCode("H")[..8];
        var hotel = (await (await admin.PostJsonAsync("/api/v1/hotels", new HotelRequest($"Report Hotel {code}", code, "Addr", "+90 212 000 0000",
            "r@example.com", new TimeOnly(14, 0), new TimeOnly(12, 0), "TRY", 0.10m, "Europe/Istanbul"), Ct)).Content.ReadAsync<HotelDto>(Ct))!;
        var type = await CreateRoomTypeAsync(admin, hotel.Id, Ct); // 1000 TRY
        await CreateRoomAsync(admin, hotel.Id, type.Id, Ct);
        await CreateRoomAsync(admin, hotel.Id, type.Id, Ct);
        var plan = (await (await admin.PostJsonAsync("/api/v1/rate-plans",
            new RatePlanRequest(hotel.Id, "Flex", UniqueCode("F"), null, null, true, 1, 0m, 0m, 1, null), Ct)).Content.ReadAsync<RatePlanDto>(Ct))!;
        var guest = (await (await admin.PostJsonAsync("/api/v1/guests", new GuestRequest("Kpi", "Guest", null, null, null, null, null, null, null, null), Ct))
            .Content.ReadAsync<GuestDto>(Ct))!;

        async Task<ReservationDto> Book(DateOnly checkIn, int nights, bool confirm)
        {
            var response = await admin.PostJsonAsync("/api/v1/reservations",
                new CreateReservationRequest(guest.Id, type.Id, plan.Id, checkIn, checkIn.AddDays(nights), 1, 0, 0m, null, null, null, confirm), Ct);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadAsync<ReservationDto>(Ct))!;
        }

        var d = new DateOnly(2032, 5, 1);
        await Book(d, 2, confirm: true);             // 1 ve 2 Mayıs
        await Book(d, 1, confirm: true);             // 1 Mayıs
        await Book(d.AddDays(1), 1, confirm: false); // Pending: satılmış sayılmaz
        var toCancel = await Book(d.AddDays(4), 1, confirm: true);
        (await admin.PostJsonAsync($"/api/v1/reservations/{toCancel.Id}/cancel", new CancelReservationRequest("test"), Ct)).EnsureSuccessStatusCode();

        var report = await admin.GetJsonAsync<ReportDto>($"/api/v1/reports/performance?hotelId={hotel.Id}&from=2032-05-01&to=2032-05-02", Ct);
        report!.AvailableRoomNights.Should().Be(4);
        report.SoldRoomNights.Should().Be(3);
        report.OccupancyPercent.Should().Be(75m);
        report.RoomRevenue.Should().Be(3000m); // vergisiz
        report.Adr.Should().Be(1000m);
        report.RevPar.Should().Be(750m);

        var wide = await admin.GetJsonAsync<ReportDto>($"/api/v1/reports/performance?hotelId={hotel.Id}&from=2032-05-01&to=2032-05-05", Ct);
        wide!.Reservations.Should().Be(4);
        wide.CancellationRatePercent.Should().Be(25m);

        var reception = await factory.CreateClient().AsUserAsync(TestUsers.Reception, Ct);
        (await reception.GetAsync("/api/v1/reports/performance?from=2032-05-01&to=2032-05-02", Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await reception.GetJsonAsync<DashboardDto>("/api/v1/reports/dashboard", Ct))!.TotalRooms.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Blocking_maintenance_ticket_takes_room_out_of_sale_until_resolved()
    {
        var admin = await factory.CreateClient().AsUserAsync(TestUsers.Admin, Ct);
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var reception = await factory.CreateClient().AsUserAsync(TestUsers.Reception, Ct);
        var tech = await factory.CreateClient().AsUserAsync(TestUsers.Maintenance, Ct);
        var hotelId = await GetHotelIdAsync(admin, "IST01", Ct);
        var type = await CreateRoomTypeAsync(manager, hotelId, Ct);
        var room = await CreateRoomAsync(manager, hotelId, type.Id, Ct);

        var ticket = (await (await reception.PostJsonAsync("/api/v1/maintenance/tickets",
            new CreateMaintenanceTicketRequest(room.Id, "Leaking tap", null, 1, BlocksRoom: true), Ct)).Content.ReadAsync<MaintenanceTicketDto>(Ct))!;
        ticket.RoomStatus.Should().Be(RoomStatus.OutOfService);

        var availability = await reception.GetJsonAsync<List<AvailabilityDto>>("/api/v1/availability?checkIn=2032-01-01&checkOut=2032-01-02", Ct);
        availability!.Single(a => a.RoomTypeId == type.Id).AvailableRooms.Should().Be(0);

        (await reception.PostAsync($"/api/v1/maintenance/tickets/{ticket.Id}/start", null, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var started = (await (await tech.PostAsync($"/api/v1/maintenance/tickets/{ticket.Id}/start", null, Ct)).Content.ReadAsync<MaintenanceTicketDto>(Ct))!;
        started.RoomStatus.Should().Be(RoomStatus.Maintenance);
        started.AssignedToName.Should().NotBeNullOrEmpty();

        var resolved = (await (await tech.PostJsonAsync($"/api/v1/maintenance/tickets/{ticket.Id}/resolve", new ResolveTicketRequest("Gasket replaced"), Ct))
            .Content.ReadAsync<MaintenanceTicketDto>(Ct))!;
        resolved.Status.Should().Be(MaintenanceStatus.Resolved);
        resolved.RoomStatus.Should().Be(RoomStatus.Ready);
    }

    [Fact]
    public async Task Housekeeping_cleans_dirty_room_and_staff_cannot_take_others_task()
    {
        var manager = await factory.CreateClient().AsUserAsync(TestUsers.Manager, Ct);
        var hk = await factory.CreateClient().AsUserAsync(TestUsers.Housekeeping, Ct);

        // Demo verisinde 103 kirli ve temizlik görevi açık.
        var tasks = await hk.GetJsonAsync<PagedResult<HousekeepingTaskDto>>("/api/v1/housekeeping/tasks?search=103", Ct);
        var task = tasks!.Items.Single(t => t.RoomNumber == "103");
        task.RoomStatus.Should().Be(RoomStatus.Dirty);

        var staff = await manager.GetJsonAsync<List<HotelOps.Application.Common.Interfaces.UserLookupDto>>("/api/v1/housekeeping/tasks/staff", Ct);
        var assigned = (await (await manager.PostJsonAsync($"/api/v1/housekeeping/tasks/{task.Id}/assign", new AssignTaskRequest(staff!.Single().Id), Ct))
            .Content.ReadAsync<HousekeepingTaskDto>(Ct))!;
        assigned.Status.Should().Be(HousekeepingStatus.Assigned);

        var started = (await (await hk.PostAsync($"/api/v1/housekeeping/tasks/{task.Id}/start", null, Ct)).Content.ReadAsync<HousekeepingTaskDto>(Ct))!;
        started.RoomStatus.Should().Be(RoomStatus.Cleaning);
        var done = (await (await hk.PostAsync($"/api/v1/housekeeping/tasks/{task.Id}/complete", null, Ct)).Content.ReadAsync<HousekeepingTaskDto>(Ct))!;
        done.Status.Should().Be(HousekeepingStatus.Completed);
        done.RoomStatus.Should().Be(RoomStatus.Ready);

        (await hk.PostAsync($"/api/v1/housekeeping/tasks/{task.Id}/complete", null, Ct)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await hk.PostJsonAsync("/api/v1/housekeeping/tasks", new CreateHousekeepingTaskRequest(1, HousekeepingTaskType.Inspection), Ct))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
