using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace HotelOps.Application;

public static class DependencyInjection
{
    /// <summary>Application katmanının servislerini DI container'a kaydeder.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Bu assembly'deki tüm AbstractValidator<T> sınıflarını otomatik bulup kaydeder.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        return services;
    }
}
