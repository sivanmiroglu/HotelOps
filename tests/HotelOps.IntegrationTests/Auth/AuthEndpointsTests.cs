using System.Net;
using System.Net.Http.Json;
using HotelOps.Application.Features.Auth;
using HotelOps.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.IntegrationTests.Auth;

public sealed class AuthEndpointsTests(HotelOpsApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_with_valid_credentials_returns_token_and_user()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(TestUsers.Reception, TestUsers.Password), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Ct);
        body!.AccessToken.Should().NotBeNullOrWhiteSpace();
        body.User.Roles.Should().Equal("Receptionist");
        body.User.HotelId.Should().NotBeNull();
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401_problem_details()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(TestUsers.Maintenance, "WrongPassword1!"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        problem!.Type.Should().Be("https://hotelops/errors/unauthorized");
        problem.Extensions.Should().ContainKey("traceId");
    }

    [Fact]
    public async Task Login_with_invalid_body_returns_400_with_field_errors()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("", ""), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct);
        problem!.Errors.Keys.Should().Contain(["Email", "Password"]);
    }

    [Fact]
    public async Task Me_without_token_returns_401()
    {
        var response = await _client.GetAsync("/api/v1/auth/me", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_with_token_returns_current_user()
    {
        await _client.AsUserAsync(TestUsers.Admin, Ct);

        var me = await _client.GetFromJsonAsync<UserInfoDto>("/api/v1/auth/me", Ct);

        me!.Email.Should().Be(TestUsers.Admin);
        me.Roles.Should().Equal("Admin");
        me.HotelId.Should().BeNull("Admin is not bound to a single hotel");
    }

    [Fact]
    public async Task Health_endpoint_is_public()
    {
        var response = await _client.GetAsync("/health", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
