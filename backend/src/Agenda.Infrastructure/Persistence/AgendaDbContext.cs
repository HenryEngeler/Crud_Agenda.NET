using Agenda.Domain.Contacts;
using Agenda.Domain.Users;
using Agenda.Infrastructure.Persistence.Audit;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure.Persistence;

public sealed class AgendaDbContext(DbContextOptions<AgendaDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Contact> Contacts => Set<Contact>();

    public DbSet<ContactAuditLog> ContactAuditLogs => Set<ContactAuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(AgendaDbContext).Assembly);
}
