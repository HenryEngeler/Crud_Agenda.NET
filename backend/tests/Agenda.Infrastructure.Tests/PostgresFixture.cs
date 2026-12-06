using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using Agenda.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Agenda.Infrastructure.Tests;

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}

/// <summary>Sobe um PostgreSQL real (Docker) uma vez por execução e aplica as migrations.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        DataSource = NpgsqlDataSource.Create(ConnectionString);
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await _container.DisposeAsync();
    }

    public AgendaDbContext CreateContext() => new(
        new DbContextOptionsBuilder<AgendaDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options);

    /// <summary>Cria um usuário novo (e-mail único) para isolar os dados de cada teste.</summary>
    public async Task<User> CreateUserAsync(string? email = null)
    {
        var user = User.Create(
            PersonName.Create("Usuário Teste"),
            EmailAddress.Create(email ?? $"user-{Guid.NewGuid():N}@mail.com"),
            "HASH",
            Now);
        await using var db = CreateContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }
}
