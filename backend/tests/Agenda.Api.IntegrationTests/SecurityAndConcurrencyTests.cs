using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Contacts;
using Shouldly;

namespace Agenda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class SecurityAndConcurrencyTests(ApiFactory factory)
{
    private static object NewContact(string name = "Ana Souza") => new
    {
        name,
        email = $"c-{Guid.NewGuid():N}@mail.com",
        phone = $"119{Random.Shared.Next(10_000_000, 99_999_999)}",
        isFavorite = false,
    };

    private static async Task<ContactDto> CreateAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/contacts", NewContact());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ContactDto>())!;
    }

    private HttpClient ClientWith(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Theory]
    [InlineData("expirado")]
    [InlineData("outra-chave")]
    [InlineData("outro-emissor")]
    [InlineData("outro-publico")]
    public async Task Token_adulterado_retorna_401_problem(string caso)
    {
        var userId = (await factory.CreateClient().RegisterAsync()).User.Id;
        var token = caso switch
        {
            "expirado" => HttpHelpers.CreateToken(userId, expires: DateTime.UtcNow.AddMinutes(-5)),
            "outra-chave" => HttpHelpers.CreateToken(userId, secret: "uma-outra-chave-qualquer-com-mais-de-32-bytes"),
            "outro-emissor" => HttpHelpers.CreateToken(userId, issuer: "emissor-falso"),
            _ => HttpHelpers.CreateToken(userId, audience: "publico-falso"),
        };

        var response = await ClientWith(token).GetAsync("/api/contacts");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await response.ReadProblemAsync()).Title.ShouldBe("Não autenticado.");
    }

    [Fact]
    public async Task Token_valido_gerado_no_teste_e_aceito()
    {
        var userId = (await factory.CreateClient().RegisterAsync()).User.Id;

        var response = await ClientWith(HttpHelpers.CreateToken(userId)).GetAsync("/api/contacts");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Edicoes_simultaneas_com_a_mesma_versao_uma_vence_e_outra_recebe_409()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();
        var created = await CreateAsync(client);
        var url = $"/api/contacts/{created.Id}";

        Task<HttpResponseMessage> Put(string name) => client.PutAsJsonAsync(url,
            new { name, email = created.Email, phone = created.Phone, version = created.Version });
        var responses = await Task.WhenAll(Put("Nome Primeiro"), Put("Nome Segundo"));

        responses.Select(r => (int)r.StatusCode).Order().ShouldBe([200, 409]);
        var winner = responses.Single(r => r.StatusCode == HttpStatusCode.OK);
        var expectedName = (await winner.Content.ReadFromJsonAsync<ContactDto>())!.Name;
        (await client.GetFromJsonAsync<ContactDto>(url))!.Name.ShouldBe(expectedName);
    }

    [Fact]
    public async Task Excluir_duas_vezes_retorna_204_e_depois_404()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();
        var created = await CreateAsync(client);

        (await client.DeleteAsync($"/api/contacts/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.DeleteAsync($"/api/contacts/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Favoritar_contato_excluido_retorna_404()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();
        var created = await CreateAsync(client);
        await client.DeleteAsync($"/api/contacts/{created.Id}");

        (await client.PatchAsync($"/api/contacts/{created.Id}/favorite", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
