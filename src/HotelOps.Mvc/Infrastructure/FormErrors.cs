using HotelOps.Application.Common.Exceptions;
using HotelOps.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Mvc.Infrastructure;

public static class FormErrors
{
    /// <summary>
    /// Servisten gelen hatayı formun üzerinde gösterilecek şekilde ModelState'e ekler.
    /// ValidationException alan bazlı hatalar taşır: her biri ilgili input'un altında görünür.
    /// Dönüş: hata bu yöntemle işlendiyse true (controller formu tekrar gösterir), değilse false (yukarı fırlat).
    /// </summary>
    public static bool TryAddTo(ModelStateDictionary modelState, Exception exception, string? prefix = null)
    {
        switch (exception)
        {
            case ValidationException ex:
                foreach (var (field, messages) in ex.Errors)
                foreach (var message in messages)
                    modelState.AddModelError(prefix is null ? field : $"{prefix}.{field}", message);
                return true;
            case NotFoundException or ForbiddenException:
                return false; // AppExceptionFilter ele alır
            case AppException ex:
                modelState.AddModelError(string.Empty, ex.Message);
                return true;
            case DomainException ex:
                modelState.AddModelError(string.Empty, ex.Message);
                return true;
            case DbUpdateConcurrencyException:
                modelState.AddModelError(string.Empty,
                    "Bu kayıt siz formu açtıktan sonra başka biri tarafından değiştirildi. Sayfayı yenileyip tekrar deneyin.");
                return true;
            default:
                return false;
        }
    }
}
