using Agenda.Infrastructure.Persistence.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agenda.Infrastructure.Persistence.Configurations;

internal sealed class ContactAuditLogConfiguration : IEntityTypeConfiguration<ContactAuditLog>
{
    public void Configure(EntityTypeBuilder<ContactAuditLog> builder)
    {
        builder.ToTable("contact_audit_logs");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Action).HasMaxLength(30).IsRequired();
        builder.Property(a => a.Payload).HasColumnType("jsonb").IsRequired();
        builder.Property(a => a.OccurredAt).IsRequired();

        // Sem FK para contacts: o histórico sobrevive à exclusão do contato (regra C8).
        builder.HasIndex(a => new { a.UserId, a.ContactId, a.OccurredAt })
            .HasDatabaseName("ix_contact_audit_logs_user_id_contact_id_occurred_at");
    }
}
