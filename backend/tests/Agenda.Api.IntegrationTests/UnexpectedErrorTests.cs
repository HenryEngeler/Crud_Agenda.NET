using System.Net;
using System.Net.Http.Headers;
using Agenda.Application.Abstractions;
using Agenda.Application.Common.Models;
using Agenda.Application.Contacts;
using Agenda.Application.Contacts.Queries;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Agenda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class UnexpectedErrorTests(ApiFactory factory)
{
    private sealed class ExplodingQueries : IContactQueries
    {
        public Task<PagedResult<ContactDto>> ListAsync(Guid userId, GetContactsQuery query, CancellationToken ct)
            => throw new InvalidOperationException("segredo interno");

        public Task<ContactDto?> GetByIdAsync(Guid userId, Guid contactId, CancellationToken ct)
            => throw new InvalidOperationException("segredo interno");

        public Task<IReadOnlyList<ContactHistoryEntryDto>> GetHistoryAsync(Guid userId, Guid contactId, CancellationToken ct)
            => throw new InvalidOperationException("segredo interno");
    }

    [Fact]
    public async Task Erro_inesperado_retorna_500_sem_detalhes()
    {
        using var exploding = factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            services.RemoveAll<IContactQueries>();
            services.AddScoped<IContactQueries, ExplodingQueries>();
        }));
        var client = exploding.CreateClient();
        var auth = await client.RegisterAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var response = await client.GetAsync("/api/contacts");

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("segredo interno");
        (await response.ReadProblemAsync()).Detail.ShouldBe("Ocorreu um erro inesperado.");
    }
}
