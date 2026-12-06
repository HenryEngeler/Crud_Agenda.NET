using Agenda.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Api.Extensions;

public static class WebApplicationExtensions
{
    /// <summary>Aplica as migrations pendentes ao iniciar (desligável por <c>Database:ApplyMigrationsOnStartup</c>).</summary>
    public static async Task ApplyMigrationsAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue("Database:ApplyMigrationsOnStartup", defaultValue: true))
            return;

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AgendaDbContext>();
        await db.Database.MigrateAsync();
    }
}
