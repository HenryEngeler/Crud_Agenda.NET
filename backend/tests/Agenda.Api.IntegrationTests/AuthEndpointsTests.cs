using System.Net;
using System.Net.Http.Json;
using Agenda.Application.Auth;
using Shouldly;

namespace Agenda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthEndpointsTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@mail.com";

    [Fact]
    public async Task Register_retorna_201_com_token_e_usuario()
    {
        var email = UniqueEmail();

        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new { name = "Ana Maria", email = email.ToUpperInvariant(), password = "Senha123" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        auth.AccessToken.ShouldNotBeNullOrWhiteSpace();
        auth.User.Email.ShouldBe(email);
        auth.ExpiresAt.ShouldBeGreaterThan(DateTime.UtcNow);
    }

    [Fact]
    public async Task Register_email_duplicado_retorna_409()
    {
        var email = UniqueEmail();
        await _client.RegisterAsync(email);

        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new { name = "Outra Pessoa", email, password = "Senha123" });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadProblemAsync()).Detail.ShouldBe("Já existe uma conta com este e-mail.");
    }

    [Fact]
    public async Task Register_senha_fraca_retorna_400_por_campo()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new { name = "Ana Maria", email = UniqueEmail(), password = "fraca" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await response.ReadProblemAsync()).Errors!.ShouldContainKey("password");
    }

    [Fact]
    public async Task Login_valido_retorna_200()
    {
        var email = UniqueEmail();
        await _client.RegisterAsync(email);

        var response = await _client.PostAsJsonAsync("/api/auth/login", new { email, password = HttpHelpers.Password });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<AuthResponse>())!.User.Email.ShouldBe(email);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Login_invalido_retorna_401_generico(bool emailExists)
    {
        var email = UniqueEmail();
        if (emailExists)
            await _client.RegisterAsync(email);

        var response = await _client.PostAsJsonAsync("/api/auth/login", new { email, password = "Errada123" });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.ReadProblemAsync()).Detail.ShouldBe("E-mail ou senha inválidos.");
    }
}
