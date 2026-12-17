using HotelOps.Application.Common.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HotelOps.Mvc.Infrastructure;

/// <summary>
/// MVC'deki global hata eşleştirmesi. API'deki GlobalExceptionHandler'ın tarayıcı karşılığı:
///  - NotFoundException  -> 404 sayfası
///  - ForbiddenException -> "Yetkisiz erişim" sayfası
/// Form doğrulama hataları burada değil, controller'da ModelState'e eklenir (FormErrors.AddTo).
/// </summary>
public sealed class AppExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        switch (context.Exception)
        {
            case NotFoundException:
                context.Result = new ViewResult { ViewName = "NotFound", StatusCode = StatusCodes.Status404NotFound };
                context.ExceptionHandled = true;
                break;
            case ForbiddenException:
                context.Result = new RedirectToActionResult("AccessDenied", "Account", null);
                context.ExceptionHandled = true;
                break;
        }
    }
}
