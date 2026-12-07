using Agenda.Application.Abstractions;
using Agenda.Infrastructure.Messaging;
using Agenda.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;
using Shouldly;

namespace Agenda.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public class DependencyInjectionTests(PostgresFixture fx)
{
    private IServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private Dictionary<string, string?> ValidSettings() => new()
    {
        ["ConnectionStrings:Postgres"] = fx.ConnectionString,
        ["Jwt:Issuer"] = "agenda-api",
        ["Jwt:Audience"] = "agenda-web",
        ["Jwt:Secret"] = "uma-chave-secreta-de-teste-com-32+bytes!",
    };

    [Fact]
    public void Resolve_todos_os_ports()
    {
        using var scope = Build(ValidSettings()).CreateScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<IContactRepository>().ShouldNotBeNull();
        sp.GetRequiredService<IUserRepository>().ShouldNotBeNull();
        sp.GetRequiredService<IUnitOfWork>().ShouldNotBeNull();
        sp.GetRequiredService<IContactQueries>().ShouldNotBeNull();
        sp.GetRequiredService<IPasswordHasher>().ShouldNotBeNull();
        sp.GetRequiredService<ITokenService>().ShouldNotBeNull();
        sp.GetRequiredService<IDateTimeProvider>().ShouldNotBeNull();
        sp.GetRequiredService<IEventPublisher>().ShouldNotBeNull();
    }

    [Fact]
    public async Task DataSource_e_descartado_com_o_container()
    {
        var provider = (ServiceProvider)Build(ValidSettings());
        var dataSource = provider.GetRequiredService<NpgsqlDataSource>();

        await provider.DisposeAsync();

        await Should.ThrowAsync<ObjectDisposedException>(async () => await dataSource.OpenConnectionAsync());
    }

    [Fact]
    public void Jwt_com_segredo_curto_falha_na_validacao()
    {
        var settings = ValidSettings();
        settings["Jwt:Secret"] = "curto";

        Should.Throw<OptionsValidationException>(
            () => _ = Build(settings).GetRequiredService<IOptions<JwtOptions>>().Value);
    }

    [Fact]
    public void Sem_connection_string_lanca()
    {
        var settings = ValidSettings();
        settings.Remove("ConnectionStrings:Postgres");

        Should.Throw<InvalidOperationException>(() => Build(settings))
            .Message.ShouldContain("ConnectionStrings:Postgres");
    }

    [Fact]
    public void Sem_RabbitMq_usa_LoggingEventPublisher()
        => Build(ValidSettings()).GetRequiredService<IEventPublisher>().ShouldBeOfType<LoggingEventPublisher>();

    [Fact]
    public void Com_RabbitMq_usa_RabbitMqEventPublisher()
    {
        var settings = ValidSettings();
        settings["RabbitMq:HostName"] = "host-que-nao-existe";

        Build(settings).GetRequiredService<IEventPublisher>().ShouldBeOfType<RabbitMqEventPublisher>();
    }

    private IServiceProvider BuildWorker(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuditWorker(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    [Fact]
    public void AddAuditWorker_sem_HostName_falha_com_mensagem_clara()
        => Should.Throw<InvalidOperationException>(() => BuildWorker(ValidSettings()))
            .Message.ShouldBe("RabbitMq:HostName não configurado: o Worker de auditoria precisa do RabbitMQ.");

    [Fact]
    public void AddAuditWorker_com_HostName_registra_o_consumidor()
    {
        var settings = ValidSettings();
        settings["RabbitMq:HostName"] = "localhost";
        var provider = BuildWorker(settings);

        provider.GetServices<IHostedService>().ShouldContain(s => s is AuditConsumerService);
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ContactAuditWriter>().ShouldNotBeNull();
    }
}
