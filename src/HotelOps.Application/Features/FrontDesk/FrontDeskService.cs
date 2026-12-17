using FluentValidation;
using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Security;
using HotelOps.Application.Common.Time;
using HotelOps.Application.Common.Validation;
using HotelOps.Application.Features.Audit;
using HotelOps.Application.Features.Reservations;
using HotelOps.Domain.Common;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;
using HotelOps.Domain.Pricing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelOps.Application.Features.FrontDesk;

public interface IFrontDeskService
{
    Task<FrontDeskSummaryDto> GetSummaryAsync(long? hotelId, CancellationToken ct = default);
    Task<IReadOnlyList<RoomRackItemDto>> GetRoomRackAsync(long? hotelId, CancellationToken ct = default);
    Task<ReservationDto> CheckInAsync(long reservationId, CheckInRequest request, CancellationToken ct = default);
    Task<InvoiceDto> CheckOutAsync(long reservationId, CancellationToken ct = default);
    Task<FolioDto> GetFolioAsync(long reservationId, CancellationToken ct = default);
    Task<FolioDto> AddChargeAsync(long reservationId, AddChargeRequest request, CancellationToken ct = default);
    Task<FolioDto> AddPaymentAsync(long reservationId, PaymentRequest request, CancellationToken ct = default);
    Task<FolioDto> RefundAsync(long reservationId, long paymentId, RefundRequest request, CancellationToken ct = default);
    Task<InvoiceDto> GetInvoiceAsync(long invoiceId, CancellationToken ct = default);
}

public sealed class FrontDeskService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IHotelClock clock,
    IReservationService reservations,
    IPaymentGateway gateway,
    IDocumentNumberGenerator numbers,
    IAuditService audit,
    IValidator<AddChargeRequest> chargeValidator,
    IValidator<PaymentRequest> paymentValidator,
    IValidator<RefundRequest> refundValidator,
    ILogger<FrontDeskService> logger) : IFrontDeskService
{
    public async Task<FrontDeskSummaryDto> GetSummaryAsync(long? hotelId, CancellationToken ct = default)
    {
        var id = currentUser.ResolveHotelFilter(hotelId) ?? throw new BusinessRuleException("HotelId is required.", "hotel-required");
        var today = await clock.TodayAsync(id, ct);
        var q = db.Reservations.AsNoTracking().Where(r => r.HotelId == id);

        var arrivals = await q.Where(r => r.CheckInDate == today && (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.Pending))
            .OrderBy(r => r.Guest.LastName).Select(ReservationListItemDto.Projection).ToListAsync(ct);
        // Çıkış günü geçmiş ama hâlâ içeride olanlar da listede görünür (geç çıkış uyarısı).
        var departures = await q.Where(r => r.Status == ReservationStatus.CheckedIn && r.CheckOutDate <= today)
            .OrderBy(r => r.CheckOutDate).Select(ReservationListItemDto.Projection).ToListAsync(ct);
        var inHouse = await q.Where(r => r.Status == ReservationStatus.CheckedIn)
            .OrderBy(r => r.Room!.RoomNumber).Select(ReservationListItemDto.Projection).ToListAsync(ct);
        return new FrontDeskSummaryDto(id, today, arrivals, departures, inHouse);
    }

    public async Task<IReadOnlyList<RoomRackItemDto>> GetRoomRackAsync(long? hotelId, CancellationToken ct = default)
    {
        var id = currentUser.ResolveHotelFilter(hotelId) ?? throw new BusinessRuleException("HotelId is required.", "hotel-required");
        var today = await clock.TodayAsync(id, ct);

        return await db.Rooms.AsNoTracking().Where(r => r.HotelId == id)
            .OrderBy(r => r.Floor).ThenBy(r => r.RoomNumber)
            .Select(room => new
            {
                room,
                TypeName = room.RoomType.Name,
                Current = db.Reservations.Where(x => x.RoomId == room.Id && x.Status == ReservationStatus.CheckedIn)
                    .Select(x => new { x.Id, Guest = x.Guest.FirstName + " " + x.Guest.LastName, x.CheckOutDate }).FirstOrDefault(),
                Arrival = db.Reservations.Where(x => x.RoomId == room.Id && x.CheckInDate == today
                                                     && (x.Status == ReservationStatus.Confirmed || x.Status == ReservationStatus.Pending))
                    .Select(x => new { x.Id, Guest = x.Guest.FirstName + " " + x.Guest.LastName }).FirstOrDefault(),
            })
            .Select(x => new RoomRackItemDto(x.room.Id, x.room.RoomNumber, x.room.Floor, x.TypeName, x.room.Status, x.room.IsActive,
                x.Current != null ? x.Current.Id : null, x.Current != null ? x.Current.Guest : null, x.Current != null ? x.Current.CheckOutDate : null,
                x.Arrival != null ? x.Arrival.Id : null, x.Arrival != null ? x.Arrival.Guest : null))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Check-in kuralları (Doküman Bölüm 14): onaylı rezervasyon, bugün konaklama aralığında, oda atanmış ve READY,
    /// misafir kimliği tam, gerekli depozito tahsil edilmiş. Rezervasyon + oda durumu TEK SaveChanges'ta (tek transaction).
    /// </summary>
    public async Task<ReservationDto> CheckInAsync(long reservationId, CheckInRequest request, CancellationToken ct = default)
    {
        if (request.RoomId is { } requestedRoom)
            await reservations.AssignRoomAsync(reservationId, new AssignRoomRequest(requestedRoom), ct);

        var r = await db.Reservations.VisibleTo(currentUser).Include(x => x.Guest).Include(x => x.Room).Include(x => x.Payments)
                    .FirstOrDefaultAsync(x => x.Id == reservationId, ct)
                ?? throw new NotFoundException(nameof(Reservation), reservationId);

        if (r.Status != ReservationStatus.Confirmed)
            throw new ReservationStateException($"Only confirmed reservations can be checked in (current: {r.Status}).");
        var today = await clock.TodayAsync(r.HotelId, ct);
        if (today < r.CheckInDate || today >= r.CheckOutDate)
            throw new BusinessRuleException($"Check-in is only possible between {r.CheckInDate:yyyy-MM-dd} and {r.CheckOutDate.AddDays(-1):yyyy-MM-dd}.", "check-in-date");
        if (r.Room is null)
            throw new BusinessRuleException("Assign a room before check-in.", "room-required");
        if (r.Room.Status != RoomStatus.Ready)
            throw new BusinessRuleException($"Room {r.Room.RoomNumber} is not ready ({r.Room.Status}).", "room-not-ready");
        if (!r.Guest.HasCompleteIdentity)
            throw new BusinessRuleException("Guest identity information is required for check-in.", "identity-required");

        var folio = Folio.Calculate(r, [], r.Payments);
        if (folio.Paid < r.RequiredDeposit)
            throw new BusinessRuleException($"Required deposit of {r.RequiredDeposit:N2} must be paid before check-in (paid: {folio.Paid:N2}).", "deposit-required");

        r.CheckIn(clock.UtcNow);
        r.Room.ChangeStatus(RoomStatus.Occupied);
        audit.Add("CheckedIn", nameof(Reservation), r.Id, r.HotelId, null, new { r.Status, r.RoomId });
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Reservation {ReservationNumber} checked in to room {RoomNumber}", r.ReservationNumber, r.Room.RoomNumber);
        return await reservations.GetByIdAsync(r.Id, ct);
    }

    /// <summary>
    /// Check-out: bakiye 0 olmalı. Rezervasyon CheckedOut, oda Dirty, housekeeping görevi ve fatura — hepsi tek SaveChanges.
    /// </summary>
    public async Task<InvoiceDto> CheckOutAsync(long reservationId, CancellationToken ct = default)
    {
        var r = await db.Reservations.VisibleTo(currentUser)
                    .Include(x => x.Guest).Include(x => x.Room).Include(x => x.RoomType).Include(x => x.Nights)
                    .Include(x => x.Charges).Include(x => x.Payments)
                    .FirstOrDefaultAsync(x => x.Id == reservationId, ct)
                ?? throw new NotFoundException(nameof(Reservation), reservationId);
        if (r.Status != ReservationStatus.CheckedIn)
            throw new ReservationStateException($"Only checked-in reservations can be checked out (current: {r.Status}).");

        var folio = Folio.Calculate(r, r.Charges, r.Payments);
        if (folio.Balance > 0)
            throw new BusinessRuleException($"Outstanding balance of {folio.Balance:N2} must be paid before check-out.", "outstanding-balance");
        if (folio.Balance < 0)
            throw new BusinessRuleException($"Overpayment of {-folio.Balance:N2} must be refunded before check-out.", "overpayment");

        var today = await clock.TodayAsync(r.HotelId, ct);
        r.CheckOut(clock.UtcNow);
        r.Room!.ChangeStatus(RoomStatus.Dirty);

        db.HousekeepingTasks.Add(new HousekeepingTask
        {
            HotelId = r.HotelId, RoomId = r.Room.Id, ReservationId = r.Id, Type = HousekeepingTaskType.CheckoutCleaning,
            Priority = 1, ScheduledDate = today, Notes = $"Check-out {r.ReservationNumber}",
        });

        var invoice = BuildInvoice(r, folio);
        invoice.InvoiceNumber = await numbers.NextAsync(DocumentSequence.Invoice, today.Year, ct);
        db.Invoices.Add(invoice);

        audit.Add("CheckedOut", nameof(Reservation), r.Id, r.HotelId, null, new { r.Status, Invoice = invoice.InvoiceNumber, folio.AmountDue });
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Reservation {ReservationNumber} checked out, invoice {InvoiceNumber}", r.ReservationNumber, invoice.InvoiceNumber);
        return await GetInvoiceAsync(invoice.Id, ct);
    }

    public async Task<FolioDto> GetFolioAsync(long reservationId, CancellationToken ct = default)
    {
        var r = await db.Reservations.AsNoTracking().VisibleTo(currentUser).Include(x => x.Charges).Include(x => x.Payments)
                    .FirstOrDefaultAsync(x => x.Id == reservationId, ct)
                ?? throw new NotFoundException(nameof(Reservation), reservationId);
        var f = Folio.Calculate(r, r.Charges, r.Payments);
        var invoiceId = await db.Invoices.Where(i => i.ReservationId == r.Id).Select(i => (long?)i.Id).FirstOrDefaultAsync(ct);

        return new FolioDto(r.Id, r.ReservationNumber, r.Status, r.CurrencyCode, f.RoomTotal, f.ChargesTotal, f.AmountDue, f.Paid, f.Balance,
            r.RequiredDeposit,
            r.Charges.OrderBy(c => c.Id).Select(c => new ChargeDto(c.Id, c.Category, c.Description, c.Quantity, c.UnitPrice, c.NetAmount, c.TaxAmount, c.TotalAmount, c.CreatedAt)).ToList(),
            r.Payments.OrderBy(p => p.Id).Select(p => new PaymentDto(p.Id, p.Type, p.Method, p.Status, p.Amount, p.RefundedAmount, p.RefundableAmount,
                p.OriginalPaymentId, p.Reference, p.FailureReason, p.CreatedAt)).ToList(),
            invoiceId);
    }

    public async Task<FolioDto> AddChargeAsync(long reservationId, AddChargeRequest request, CancellationToken ct = default)
    {
        await chargeValidator.ValidateAndThrowAppAsync(request, ct);
        var r = await db.Reservations.VisibleTo(currentUser).Include(x => x.Hotel).FirstOrDefaultAsync(x => x.Id == reservationId, ct)
                ?? throw new NotFoundException(nameof(Reservation), reservationId);
        if (r.Status != ReservationStatus.CheckedIn)
            throw new ReservationStateException("Charges can only be posted to an in-house (checked-in) reservation.");

        var net = PriceCalculator.Round(request.UnitPrice * request.Quantity);
        var tax = PriceCalculator.Round(net * r.Hotel.TaxRate);
        var charge = new ReservationCharge
        {
            ReservationId = r.Id, Category = request.Category, Description = request.Description.Trim(), Quantity = request.Quantity,
            UnitPrice = request.UnitPrice, NetAmount = net, TaxAmount = tax, TotalAmount = net + tax,
        };
        r.Charges.Add(charge);
        await db.SaveChangesAsync(ct);
        audit.Add("ChargeAdded", nameof(Reservation), r.Id, r.HotelId, null, new { charge.Id, charge.Category, charge.TotalAmount });
        await db.SaveChangesAsync(ct);
        return await GetFolioAsync(r.Id, ct);
    }

    /// <summary>Tahsilat. Bakiyeden fazla alınamaz. Sağlayıcı reddederse "Failed" kaydı tutulur ve 400 döner.</summary>
    public async Task<FolioDto> AddPaymentAsync(long reservationId, PaymentRequest request, CancellationToken ct = default)
    {
        await paymentValidator.ValidateAndThrowAppAsync(request, ct);
        var r = await db.Reservations.VisibleTo(currentUser).Include(x => x.Charges).Include(x => x.Payments)
                    .FirstOrDefaultAsync(x => x.Id == reservationId, ct)
                ?? throw new NotFoundException(nameof(Reservation), reservationId);
        if (r.Status == ReservationStatus.CheckedOut)
            throw new ReservationStateException("The folio of a checked-out reservation is closed.");

        var folio = Folio.Calculate(r, r.Charges, r.Payments);
        if (request.Amount > folio.Balance)
            throw new PaymentException($"Payment amount exceeds the open balance ({folio.Balance:N2}).");

        var payment = new Payment
        {
            ReservationId = r.Id, HotelId = r.HotelId, Type = PaymentType.Payment, Method = request.Method,
            Amount = request.Amount, Reference = request.Reference?.Trim(),
        };
        var result = request.Method == PaymentMethod.Cash
            ? new GatewayResult(true, null, null) // nakit POS'a gitmez
            : await gateway.ChargeAsync(request.Amount, r.CurrencyCode, request.Reference, ct);

        payment.Status = result.Success ? PaymentStatus.Completed : PaymentStatus.Failed;
        payment.GatewayTransactionId = result.TransactionId;
        payment.FailureReason = result.Error;
        payment.ProcessedAt = clock.UtcNow;
        r.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        audit.Add(result.Success ? "PaymentReceived" : "PaymentFailed", nameof(Payment), payment.Id, r.HotelId, null,
            new { payment.ReservationId, payment.Amount, payment.Method, payment.Status });
        await db.SaveChangesAsync(ct);

        if (!result.Success)
        {
            logger.LogWarning("Payment {PaymentId} for reservation {ReservationId} failed: {Error}", payment.Id, r.Id, result.Error);
            throw new PaymentException($"Payment was declined: {result.Error}");
        }
        return await GetFolioAsync(r.Id, ct);
    }

    public async Task<FolioDto> RefundAsync(long reservationId, long paymentId, RefundRequest request, CancellationToken ct = default)
    {
        await refundValidator.ValidateAndThrowAppAsync(request, ct);
        if (!currentUser.IsInAnyRole(Roles.Admin, Roles.HotelManager))
            throw new ForbiddenException("Only managers can issue refunds.");

        var r = await db.Reservations.VisibleTo(currentUser).Include(x => x.Payments).FirstOrDefaultAsync(x => x.Id == reservationId, ct)
                ?? throw new NotFoundException(nameof(Reservation), reservationId);
        var original = r.Payments.FirstOrDefault(p => p.Id == paymentId) ?? throw new NotFoundException(nameof(Payment), paymentId);
        if (request.Amount > original.RefundableAmount)
            throw new PaymentException($"Refund amount exceeds the refundable amount ({original.RefundableAmount:N2}).");

        var result = original.Method == PaymentMethod.Cash
            ? new GatewayResult(true, null, null)
            : await gateway.RefundAsync(original.GatewayTransactionId, request.Amount, ct);
        if (!result.Success)
            throw new PaymentException($"Refund was declined: {result.Error}");

        original.RefundedAmount += request.Amount;
        original.Status = original.RefundedAmount == original.Amount ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
        var refund = new Payment
        {
            ReservationId = r.Id, HotelId = r.HotelId, Type = PaymentType.Refund, Method = original.Method, Status = PaymentStatus.Completed,
            Amount = request.Amount, OriginalPaymentId = original.Id, Reference = request.Reason, GatewayTransactionId = result.TransactionId,
            ProcessedAt = clock.UtcNow,
        };
        r.Payments.Add(refund);
        audit.Add("Refunded", nameof(Payment), original.Id, r.HotelId, null, new { request.Amount, request.Reason });
        await db.SaveChangesAsync(ct);
        return await GetFolioAsync(r.Id, ct);
    }

    public async Task<InvoiceDto> GetInvoiceAsync(long invoiceId, CancellationToken ct = default) =>
        await db.Invoices.AsNoTracking().VisibleTo(currentUser).Where(i => i.Id == invoiceId)
            .Select(i => new InvoiceDto(i.Id, i.InvoiceNumber, i.ReservationId, i.Reservation.ReservationNumber, i.Reservation.Hotel.Name,
                i.GuestName, i.CurrencyCode, i.IssuedAt, i.SubTotal, i.DiscountTotal, i.TaxTotal, i.GrandTotal, i.PaidAmount,
                i.Lines.OrderBy(l => l.Id).Select(l => new InvoiceLineDto(l.Description, l.Quantity, l.UnitPrice, l.DiscountAmount, l.TaxAmount, l.TotalAmount)).ToList()))
            .FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Invoice), invoiceId);

    private Invoice BuildInvoice(Reservation r, Folio.Summary folio)
    {
        var invoice = new Invoice
        {
            HotelId = r.HotelId, ReservationId = r.Id, GuestName = $"{r.Guest.FirstName} {r.Guest.LastName}", CurrencyCode = r.CurrencyCode,
            IssuedAt = clock.UtcNow, PaidAmount = folio.Paid,
        };
        foreach (var n in r.Nights.OrderBy(n => n.StayDate))
            invoice.Lines.Add(new InvoiceLine
            {
                Description = $"{r.RoomType.Name} - {n.StayDate:dd.MM.yyyy}", Quantity = 1, UnitPrice = n.BaseRate,
                DiscountAmount = n.DiscountAmount, TaxAmount = n.TaxAmount, TotalAmount = n.NetAmount,
            });
        foreach (var c in r.Charges.OrderBy(c => c.Id))
            invoice.Lines.Add(new InvoiceLine
            {
                Description = $"{c.Category}: {c.Description}", Quantity = c.Quantity, UnitPrice = c.UnitPrice,
                TaxAmount = c.TaxAmount, TotalAmount = c.TotalAmount,
            });

        invoice.SubTotal = r.SubTotal + r.Charges.Sum(c => c.NetAmount);
        invoice.DiscountTotal = r.DiscountTotal;
        invoice.TaxTotal = invoice.Lines.Sum(l => l.TaxAmount);
        invoice.GrandTotal = invoice.Lines.Sum(l => l.TotalAmount);
        return invoice;
    }
}
