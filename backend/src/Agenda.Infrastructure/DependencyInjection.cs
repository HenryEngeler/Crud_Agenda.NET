using Agenda.Application.Abstractions;
using Agenda.Infrastructure.Messaging;
using Agenda.Infrastructure.Persistence;
using Agenda.Infrastructure.Persistence.Repositories;
using Agenda.Infrastructure.Queries;
using Agenda.Infrastructure.Security;
using Agenda.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Agenda.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Postgres";

    /// <summary>Tudo o que a API precisa: persistência, segurança e mensageria.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        => services
            .AddPersistence(configuration)
            .AddSecurity(configuration)
            .AddMessaging(configuration);

    /// <summary>Worker de auditoria: persistência, RabbitMQ (obrigatório) e o consumidor da fila.</summary>
    public static IServiceCollection AddAuditWorker(this IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration[$"{RabbitMqOptions.SectionName}:{nameof(RabbitMqOptions.HostName)}"]))
            throw new InvalidOperationException(
                "RabbitMq:HostName não configurado: o Worker de auditoria precisa do RabbitMQ.");

        services
            .AddPersistence(configuration)
            .AddMessaging(configuration)
            .AddHostedService<AuditConsumerService>();
        return services;
    }

    /// <summary>EF Core (escrita), Dapper (leitura) e relógio.</summary>
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException($"Configuração 'ConnectionStrings:{ConnectionStringName}' não encontrada.");

        // Um pool de conexões só, compartilhado por EF Core e Dapper; registrado por fábrica para o
        // container descartá-lo ao encerrar.
        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        services.AddDbContext<AgendaDbContext>((sp, options) => options
            .UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>())
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IContactQueries, ContactQueries>();

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();

        return services;
    }

    /// <summary>Hash de senha e emissão de JWT (opções validadas na inicialização).</summary>
    public static IServiceCollection AddSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IPasswordHasher, PasswordHasherService>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        return services;
    }

    /// <summary>RabbitMQ quando <c>RabbitMq:HostName</c> está configurado; senão, publicador que só loga.</summary>
    public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(RabbitMqOptions.SectionName);
        services.Configure<RabbitMqOptions>(section);

        if (string.IsNullOrWhiteSpace(section[nameof(RabbitMqOptions.HostName)]))
        {
            services.AddSingleton<IEventPublisher, LoggingEventPublisher>();
            return services;
        }

        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();
        services.AddScoped<ContactAuditWriter>(); // usado pelo AuditConsumerService (Worker)

        return services;
    }
}
