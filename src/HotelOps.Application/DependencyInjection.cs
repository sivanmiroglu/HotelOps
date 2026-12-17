using FluentValidation;
using HotelOps.Application.Common.Time;
using HotelOps.Application.Features.Audit;
using HotelOps.Application.Features.FrontDesk;
using HotelOps.Application.Features.Guests;
using HotelOps.Application.Features.Operations;
using HotelOps.Application.Features.Reports;
using HotelOps.Application.Features.Reservations;
using HotelOps.Application.Features.Hotels;
using HotelOps.Application.Features.Pricing;
using HotelOps.Application.Features.Rates;
using HotelOps.Application.Features.Rooms;
using HotelOps.Application.Features.RoomTypes;
using Microsoft.Extensions.DependencyInjection;

namespace HotelOps.Application;

public static class DependencyInjection
{
    /// <summary>Application katmanının servislerini DI container'a kaydeder.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Bu assembly'deki tüm AbstractValidator<T> sınıflarını otomatik bulup kaydeder.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        // Use-case servisleri. Scoped: her HTTP isteği için bir örnek (DbContext ile aynı ömür).
        services.AddScoped<IHotelService, HotelService>();
        services.AddScoped<IRoomTypeService, RoomTypeService>();
        services.AddScoped<IRoomService, RoomService>();
        services.AddScoped<IGuestService, GuestService>();
        services.AddScoped<IRatePlanService, RatePlanService>();
        services.AddScoped<IPricingService, PricingService>();
        services.AddScoped<IHotelClock, HotelClock>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IReservationService, ReservationService>();
        services.AddScoped<IFrontDeskService, FrontDeskService>();
        services.AddScoped<IHousekeepingService, HousekeepingService>();
        services.AddScoped<IMaintenanceService, MaintenanceService>();
        services.AddScoped<IReportService, ReportService>();

        return services;
    }
}
