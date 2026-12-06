using System.Net;
using Agenda.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Agenda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class InfrastructureEndpointsTests(ApiFactory factory)
{
    [Fact]
    public async Task Health_retorna_200_e_banco_migrado()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AgendaDbContext>();
        (await db.Database.GetAppliedMigrationsAsync()).ShouldContain(m => m.EndsWith("_InitialCreate"));
    }

    [Fact]
    public async Task Swagger_json_documenta_rotas_e_bearer()
    {
        var response = await factory.CreateClient().GetAsync("/swagger/v1/swagger.json");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        json.ShouldContain("/api/contacts/{id}");
        json.ShouldContain("/api/auth/login");
        json.ShouldContain("bearer", Case.Insensitive);
        json.ShouldContain("Agenda de Contatos API");
    }

    [Fact]
    public async Task Swagger_ui_disponivel()
        => (await factory.CreateClient().GetAsync("/swagger/index.html")).StatusCode.ShouldBe(HttpStatusCode.OK);

    [Theory]
    [InlineData("http://localhost:5173", true)]
    [InlineData("http://evil.test", false)]
    public async Task Cors_libera_so_a_origem_do_front(string origin, bool allowed)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/contacts");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");

        var response = await factory.CreateClient().SendAsync(request);

        if (allowed)
            response.Headers.GetValues("Access-Control-Allow-Origin").ShouldBe([origin]);
        else
            response.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }
}
