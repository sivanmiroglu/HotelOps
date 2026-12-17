using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Features.FrontDesk;
using HotelOps.Domain.Common;
using HotelOps.Domain.Enums;
using HotelOps.Mvc.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HotelOps.Mvc.Controllers;

[Authorize(Roles = Roles.Groups.FrontOffice)]
public sealed class FrontDeskController(IFrontDeskService frontDesk, ICurrentUser currentUser, LookupService lookups) : Controller
{
    /// <summary>Ön büro ekranı: bugünün girişleri/çıkışları + room rack.</summary>
    public async Task<IActionResult> Index(long? hotelId, CancellationToken ct)
    {
        hotelId ??= currentUser.HotelId;
        ViewData["Hotels"] = await lookups.HotelsAsync(hotelId, ct);
        if (hotelId is null)
            return View((Summary: (FrontDeskSummaryDto?)null, Rack: (IReadOnlyList<RoomRackItemDto>)[]));
        return View((Summary: (FrontDeskSummaryDto?)await frontDesk.GetSummaryAsync(hotelId, ct), Rack: await frontDesk.GetRoomRackAsync(hotelId, ct)));
    }

    [HttpPost]
    public Task<IActionResult> CheckIn(long id, CancellationToken ct) =>
        RunAsync(id, () => frontDesk.CheckInAsync(id, new CheckInRequest(), ct), "Check-in yapıldı.");

    [HttpPost]
    public async Task<IActionResult> CheckOut(long id, CancellationToken ct)
    {
        var errors = new ModelStateDictionary();
        try
        {
            var invoice = await frontDesk.CheckOutAsync(id, ct);
            TempData["Success"] = $"Check-out yapıldı. Fatura {invoice.InvoiceNumber} oluşturuldu.";
            return RedirectToAction(nameof(Invoice), new { id = invoice.Id });
        }
        catch (Exception ex) when (FormErrors.TryAddTo(errors, ex))
        {
            TempData["Error"] = Join(errors);
            return RedirectToAction("Details", "Reservations", new { id });
        }
    }

    [HttpPost]
    public Task<IActionResult> AddCharge(long id, ChargeCategory category, string? description, int quantity, decimal unitPrice, CancellationToken ct) =>
        RunAsync(id, () => frontDesk.AddChargeAsync(id, new AddChargeRequest(category, description ?? "", quantity, unitPrice), ct), "Harcama eklendi.");

    [HttpPost]
    public Task<IActionResult> AddPayment(long id, decimal amount, PaymentMethod method, string? reference, CancellationToken ct) =>
        RunAsync(id, () => frontDesk.AddPaymentAsync(id, new PaymentRequest(amount, method, reference), ct), "Ödeme alındı.");

    [HttpPost]
    [Authorize(Roles = Roles.Groups.Management)]
    public Task<IActionResult> Refund(long id, long paymentId, decimal amount, string? reason, CancellationToken ct) =>
        RunAsync(id, () => frontDesk.RefundAsync(id, paymentId, new RefundRequest(amount, reason ?? ""), ct), "İade yapıldı.");

    public async Task<IActionResult> Invoice(long id, CancellationToken ct) => View(await frontDesk.GetInvoiceAsync(id, ct));

    private async Task<IActionResult> RunAsync(long reservationId, Func<Task> action, string success)
    {
        var errors = new ModelStateDictionary();
        try
        {
            await action();
            TempData["Success"] = success;
        }
        catch (Exception ex) when (FormErrors.TryAddTo(errors, ex))
        {
            TempData["Error"] = Join(errors);
        }
        return RedirectToAction("Details", "Reservations", new { id = reservationId });
    }

    private static string Join(ModelStateDictionary errors) =>
        string.Join(" ", errors.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
}
