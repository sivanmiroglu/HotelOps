using FluentValidation;
using AppValidationException = HotelOps.Application.Common.Exceptions.ValidationException;

namespace HotelOps.Application.Common.Validation;

public static class ValidationExtensions
{
    /// <summary>
    /// FluentValidation sonucunu bizim ValidationException'ımıza çevirir.
    /// Böylece hem API hem MVC aynı hata tipini görür.
    /// </summary>
    public static async Task ValidateAndThrowAppAsync<T>(
        this IValidator<T> validator, T instance, CancellationToken cancellationToken = default)
    {
        var result = await validator.ValidateAsync(instance, cancellationToken);
        if (result.IsValid)
            return;

        var errors = result.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

        throw new AppValidationException(errors);
    }
}
