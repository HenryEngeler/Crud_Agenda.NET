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
}
