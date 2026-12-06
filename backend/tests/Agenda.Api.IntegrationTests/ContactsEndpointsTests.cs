using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Common.Models;
using Agenda.Application.Contacts;
using Agenda.Domain.Contacts;
using Shouldly;

namespace Agenda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ContactsEndpointsTests(ApiFactory factory)
{
    private static object NewContact(string name = "Ana Souza", string email = "ana@mail.com",
        string phone = "(11) 91234-5678", bool isFavorite = false) => new { name, email, phone, isFavorite };

    private static async Task<ContactDto> CreateAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/contacts", body);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<ContactDto>())!;
    }

    [Fact]
    public async Task Fluxo_completo_crud()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();

        var create = await client.PostAsJsonAsync("/api/contacts", NewContact());
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = (await create.Content.ReadFromJsonAsync<ContactDto>())!;
        create.Headers.Location!.AbsolutePath.ShouldEndWith($"/api/contacts/{created.Id}");
        created.PhoneFormatted.ShouldBe("(11) 91234-5678");

        (await client.GetFromJsonAsync<ContactDto>($"/api/contacts/{created.Id}"))!.Email.ShouldBe("ana@mail.com");

        var put = await client.PutAsJsonAsync($"/api/contacts/{created.Id}",
            new { name = "Ana Souza Lima", email = "ana@mail.com", phone = "11912345678", version = created.Version });
        put.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await put.Content.ReadFromJsonAsync<ContactDto>())!.Name.ShouldBe("Ana Souza Lima");

        var patch = await client.PatchAsync($"/api/contacts/{created.Id}/favorite", null);
        (await patch.Content.ReadFromJsonAsync<ContactDto>())!.IsFavorite.ShouldBeTrue();

        (await client.DeleteAsync($"/api/contacts/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync($"/api/contacts/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var events = factory.Events.Published.Where(e => e switch
        {
            ContactCreated c => c.ContactId == created.Id,
            ContactUpdated u => u.ContactId == created.Id,
            ContactFavoriteToggled t => t.ContactId == created.Id,
            ContactDeleted d => d.ContactId == created.Id,
            _ => false,
        }).Select(e => e.GetType().Name).ToList();
        events.ShouldBe(["ContactCreated", "ContactUpdated", "ContactFavoriteToggled", "ContactDeleted"]);
    }

    [Fact]
    public async Task Listagem_com_busca_paginacao_e_favoritos()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();
        await CreateAsync(client, NewContact("Ana Souza", "ana@mail.com", "11911111111"));
        await CreateAsync(client, NewContact("Bia Rocha", "bia@mail.com", "11922222222", isFavorite: true));
        await CreateAsync(client, NewContact("Caio Lima", "caio@mail.com", "11933333333"));

        var search = await client.GetFromJsonAsync<PagedResult<ContactDto>>("/api/contacts?search=ana&pageSize=2");
        search!.Items.Select(c => c.Name).ShouldBe(["Ana Souza"]);

        var page = await client.GetFromJsonAsync<PagedResult<ContactDto>>("/api/contacts?pageSize=2");
        page!.TotalCount.ShouldBe(3);
        page.TotalPages.ShouldBe(2);
        page.Items[0].Name.ShouldBe("Bia Rocha");
    }

    [Fact]
    public async Task Criar_invalido_retorna_400_com_name_email_phone()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/contacts", NewContact("Al", "x", "1"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors!.Keys.ShouldBe(["name", "email", "phone"], ignoreOrder: true);
    }

    [Fact]
    public async Task Criar_duplicado_retorna_409()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();
        await CreateAsync(client, NewContact());

        var response = await client.PostAsJsonAsync("/api/contacts", NewContact(name: "Outra Ana", phone: "11999998888"));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadProblemAsync()).Detail.ShouldBe("Você já possui um contato com este e-mail.");
    }

    [Fact]
    public async Task Put_com_versao_antiga_retorna_409()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();
        var created = await CreateAsync(client, NewContact());

        var first = await client.PutAsJsonAsync($"/api/contacts/{created.Id}",
            new { name = "Nome Um", email = "ana@mail.com", phone = "11912345678", version = created.Version });
        var second = await client.PutAsJsonAsync($"/api/contacts/{created.Id}",
            new { name = "Nome Dois", email = "ana@mail.com", phone = "11912345678", version = created.Version });

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Put_sem_version_retorna_400()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();
        var created = await CreateAsync(client, NewContact());

        var response = await client.PutAsJsonAsync($"/api/contacts/{created.Id}",
            new { name = "Nome Novo", email = "ana@mail.com", phone = "11912345678" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.ReadProblemAsync();
        problem.Errors!.ShouldContainKey("version");
    }

    [Fact]
    public async Task Isolamento_entre_usuarios_retorna_404_em_todas_as_rotas()
    {
        var (owner, _) = await factory.AuthenticatedClientAsync();
        var (stranger, _) = await factory.AuthenticatedClientAsync();
        var created = await CreateAsync(owner, NewContact());
        var url = $"/api/contacts/{created.Id}";

        (await stranger.GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await stranger.PutAsJsonAsync(url, new { name = "Hacker", email = "h@mail.com", phone = "11900000000", version = created.Version }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await stranger.PatchAsync($"{url}/favorite", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await stranger.DeleteAsync(url)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await stranger.GetFromJsonAsync<List<ContactHistoryEntryDto>>($"{url}/history"))!.ShouldBeEmpty();

        (await owner.GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Sem_token_retorna_401_problem()
    {
        var response = await factory.CreateClient().GetAsync("/api/contacts");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.ReadProblemAsync()).Detail.ShouldBe("Sessão inválida ou expirada.");
    }

    [Fact]
    public async Task Token_invalido_retorna_401_problem()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "eyJhbGciOiJIUzI1NiJ9.e30.assinatura");

        var response = await client.GetAsync("/api/contacts");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.ReadProblemAsync()).Detail.ShouldBe("Sessão inválida ou expirada.");
    }

    [Theory]
    [InlineData("?pageSize=100", "pageSize")]
    [InlineData("?page=999999999", "page")]
    [InlineData("?sortBy=phone", "sortBy")]
    public async Task Paginacao_invalida_retorna_400(string query, string field)
    {
        var (client, _) = await factory.AuthenticatedClientAsync();

        var response = await client.GetAsync($"/api/contacts{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors!.ShouldContainKey(field);
    }
}
