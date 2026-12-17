using FluentValidation;
using HotelOps.Application.Common.Validation;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HotelOps.Api.Infrastructure;

/// <summary>
/// Her action çalışmadan önce, parametreleri için kayıtlı bir FluentValidation validator'ı varsa çalıştırır.
/// Geçersizse ValidationException fırlar -> GlobalExceptionHandler 400 döner.
/// Böylece her controller'da "if (!valid) return BadRequest()" yazmayız.
/// </summary>
public sealed class ValidationFilter(IServiceProvider serviceProvider) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
                continue;

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (serviceProvider.GetService(validatorType) is not IValidator validator)
                continue;

            var validateMethod = typeof(ValidationExtensions)
                .GetMethod(nameof(ValidationExtensions.ValidateAndThrowAppAsync))!
                .MakeGenericMethod(argument.GetType());

            await (Task)validateMethod.Invoke(null, [validator, argument, context.HttpContext.RequestAborted])!;
        }

        await next();
    }
}
