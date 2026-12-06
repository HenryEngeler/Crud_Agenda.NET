using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Auth;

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
}
