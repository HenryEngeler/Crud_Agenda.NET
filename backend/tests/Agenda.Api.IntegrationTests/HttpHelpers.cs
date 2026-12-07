using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Agenda.Application.Auth;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Agenda.Api.IntegrationTests;

public sealed record ProblemDetailsDto(string? Title, int? Status, string? Detail, Dictionary<string, string[]>? Errors);

public static class HttpHelpers
{
    public const string Password = "Senha123";

    public static async Task<AuthResponse> RegisterAsync(this HttpClient client, string? email = null)
    {
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Usuário Teste",
            email = email ?? $"user-{Guid.NewGuid():N}@mail.com",
            password = Password,
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    /// <summary>Cliente já autenticado com um usuário novo.</summary>
    public static async Task<(HttpClient Client, AuthResponse Auth)> AuthenticatedClientAsync(this ApiFactory factory)
    {
        var client = factory.CreateClient();
        var auth = await client.RegisterAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth);
    }

    public static async Task<ProblemDetailsDto> ReadProblemAsync(this HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ProblemDetailsDto>())!;

    /// <summary>Gera um JWT arbitrário (para simular tokens expirados, de outra chave, emissor ou público).</summary>
    public static string CreateToken(
        Guid userId,
        string secret = ApiFactory.JwtSecret,
        string issuer = TestJwt.Issuer,
        string audience = TestJwt.Audience,
        DateTime? expires = null)
    {
        var expiresAt = expires ?? DateTime.UtcNow.AddMinutes(10);
        var issuedAt = expiresAt.AddMinutes(-60);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = issuedAt,
            NotBefore = issuedAt,
            Expires = expiresAt,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, "teste@mail.com"),
                new Claim("name", "Usuário Teste"),
            ]),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256),
        });
    }
}
