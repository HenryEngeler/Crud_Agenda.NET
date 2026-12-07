using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Agenda.Infrastructure.Persistence;

/// <summary>Usado só pelo <c>dotnet ef</c> para gerar/aplicar migrations fora da API.</summary>
[ExcludeFromCodeCoverage(Justification = "Usado apenas pelas ferramentas do EF Core.")]
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AgendaDbContext>
{
    private const string DefaultConnection = "Host=localhost;Database=agenda;Username=agenda;Password=agenda";

    public AgendaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres") ?? DefaultConnection;

        return new AgendaDbContext(new DbContextOptionsBuilder<AgendaDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options);
    }
}
