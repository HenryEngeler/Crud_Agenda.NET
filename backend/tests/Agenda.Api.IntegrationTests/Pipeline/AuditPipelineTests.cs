using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Contacts;
using Shouldly;

namespace Agenda.Api.IntegrationTests.Pipeline;

[Collection(PipelineCollection.Name)]
public class AuditPipelineTests(PipelineFactory factory)
{
    [Fact]
    public async Task Acoes_na_api_aparecem_no_historico_via_worker()
    {
        var client = factory.CreateClient();
        var auth = await client.RegisterAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var create = await client.PostAsJsonAsync("/api/contacts",
            new { name = "Ana Souza", email = "ana@mail.com", phone = "11912345678", isFavorite = false });
        create.EnsureSuccessStatusCode();
        var contact = (await create.Content.ReadFromJsonAsync<ContactDto>())!;
        var url = $"/api/contacts/{contact.Id}";

        (await client.PutAsJsonAsync(url,
            new { name = "Ana Souza Lima", email = "ana@mail.com", phone = "11912345678", version = contact.Version }))
            .EnsureSuccessStatusCode();
        (await client.PatchAsync($"{url}/favorite", null)).EnsureSuccessStatusCode();
        (await client.DeleteAsync(url)).EnsureSuccessStatusCode();

        List<ContactHistoryEntryDto> history = [];
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (history.Count < 4 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(200);
            history = (await client.GetFromJsonAsync<List<ContactHistoryEntryDto>>($"{url}/history"))!;
        }

        var ordered = history.OrderBy(h => h.OccurredAt).ToList();
        ordered.Select(h => h.Action).ShouldBe(["Created", "Updated", "FavoriteToggled", "Deleted"]);
        ordered[1].Payload.ShouldContain("Ana Souza Lima");
    }
}
