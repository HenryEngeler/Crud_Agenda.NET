using System.Net;
using System.Net.Http.Json;
using System.Text;
using Agenda.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Agenda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class BindingAndSessionTests(ApiFactory factory)
{
    [Fact]
    public async Task Tipo_errado_no_corpo_retorna_chave_do_campo_em_portugues()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();

        var response = await client.PostAsync("/api/contacts", new StringContent(
            """{"name":"Ana Souza","email":"ana@mail.com","phone":"11912345678","isFavorite":"talvez"}""",
            Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var raw = await response.Content.ReadAsStringAsync();
        raw.ShouldContain("traceId");
        var problem = await response.ReadProblemAsync();
        problem.Title.ShouldBe("Dados inválidos.");
        problem.Errors!.Keys.ShouldBe(["isFavorite"]);
        problem.Errors["isFavorite"].ShouldBe(["Valor em formato inválido."]);
    }

    [Fact]
    public async Task Tipo_errado_na_query_retorna_chave_camelCase()
    {
        var (client, _) = await factory.AuthenticatedClientAsync();

        var response = await client.GetAsync("/api/contacts?descending=abc");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.ReadProblemAsync();
        problem.Errors!.Keys.ShouldBe(["descending"]);
        problem.Errors["descending"].Single().ShouldNotContain("is not valid");
    }

    [Fact]
    public async Task Token_de_usuario_removido_retorna_401_ao_criar_contato()
    {
        var (client, auth) = await factory.AuthenticatedClientAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AgendaDbContext>();
            await db.Users.Where(u => u.Id == auth.User.Id).ExecuteDeleteAsync();
        }

        var response = await client.PostAsJsonAsync("/api/contacts",
            new { name = "Ana Souza", email = "ana@mail.com", phone = "11912345678", isFavorite = false });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.ReadProblemAsync()).Detail.ShouldBe("Sessão inválida ou expirada.");
    }
}
