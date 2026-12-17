using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

/// <summary>Kimlik doğrulama (Doküman Bölüm 20).</summary>
[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
public sealed class AuthController(IAuthService authService, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>E-posta ve parola ile giriş yapar, JWT access token döner.</summary>
    /// <remarks>Demo kullanıcı: reception@hotelops.local / Password123!</remarks>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        // Controller'da iş mantığı yok (Doküman Bölüm 33): sadece servisi çağırıp sonucu döner.
        var response = await authService.LoginAsync(request, cancellationToken);
        return Ok(response);
    }

    /// <summary>Token sahibi kullanıcının bilgilerini döner.</summary>
    [HttpGet("me")]
    [ProducesResponseType<UserInfoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserInfoDto>> Me(CancellationToken cancellationToken)
    {
        var user = await authService.GetUserInfoAsync(currentUser.UserId!, cancellationToken);
        return Ok(user);
    }
}
