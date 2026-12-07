using Agenda.Infrastructure.Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Agenda.Api.IntegrationTests.Pipeline;

[CollectionDefinition(Name)]
public sealed class PipelineCollection : ICollectionFixture<PipelineFactory>
{
    public const string Name = "pipeline";
}

/// <summary>
/// API real + RabbitMQ real + consumidor do Worker (AuditConsumerService) no mesmo host:
/// nenhum fake, o evento percorre o caminho completo até o histórico.
/// </summary>
public sealed class PipelineFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine")
        .WithUsername("agenda")
        .WithPassword("agenda")
        .Build();

    public Task InitializeAsync() => Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _rabbit.DisposeAsync().AsTask());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:Issuer", TestJwt.Issuer);
        builder.UseSetting("Jwt:Audience", TestJwt.Audience);
        builder.UseSetting("Jwt:Secret", ApiFactory.JwtSecret);
        builder.UseSetting("RabbitMq:HostName", _rabbit.Hostname);
        builder.UseSetting("RabbitMq:Port", _rabbit.GetMappedPublicPort(5672).ToString());
        builder.UseSetting("RabbitMq:UserName", "agenda");
        builder.UseSetting("RabbitMq:Password", "agenda");

        builder.ConfigureTestServices(services => services.AddHostedService<AuditConsumerService>());
    }
}
