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

    /// <summary>Registra persistência (EF + Dapper), segurança, relógio e publicação de eventos.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException($"Configuração 'ConnectionStrings:{ConnectionStringName}' não encontrada.");

        // Persistência: EF Core (escrita) e Dapper sobre NpgsqlDataSource (leitura).
        services.AddSingleton(NpgsqlDataSource.Create(connectionString));
        services.AddDbContext<AgendaDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IContactQueries, ContactQueries>();

        // Segurança.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IPasswordHasher, PasswordHasherService>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<IEventPublisher, LoggingEventPublisher>();

        return services;
    }
}
