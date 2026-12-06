using System.Net;
using System.Text;
using Shouldly;

namespace Agenda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ErrorHandlingTests(ApiFactory factory)
{
    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    [Fact]
    public async Task Json_malformado_retorna_400()
    {
        var response = await factory.CreateClient().PostAsync("/api/auth/register", Json("{"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Tipo_errado_retorna_400_camelCase()
    {
        var response = await factory.CreateClient().PostAsync("/api/auth/register",
            Json("""{"name": 1, "email": [], "password": true}"""));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.ReadProblemAsync();
        problem.Errors!.Keys.ShouldBeSubsetOf(["name", "email", "password"]);
        problem.Errors.Values.SelectMany(v => v).ShouldAllBe(m => !m.Contains("System."));
    }
}
