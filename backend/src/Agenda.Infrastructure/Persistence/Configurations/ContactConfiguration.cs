using Agenda.Domain.Contacts;
using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agenda.Infrastructure.Persistence.Configurations;

internal sealed class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public const string UniqueEmailIndex = "ix_contacts_user_id_email";
    public const string UniquePhoneIndex = "ix_contacts_user_id_phone";

    public void Configure(EntityTypeBuilder<Contact> builder)
    {
        builder.ToTable("contacts");
        builder.HasKey(c => c.Id);
        builder.Ignore(c => c.DomainEvents);

        builder.Property(c => c.Name)
            .HasConversion(v => v.Value, s => PersonName.Create(s))
            .HasMaxLength(PersonName.MaxLength)
            .IsRequired();

        builder.Property(c => c.Email)
            .HasConversion(v => v.Value, s => EmailAddress.Create(s))
            .HasMaxLength(EmailAddress.MaxLength)
            .IsRequired();

        builder.Property(c => c.Phone)
            .HasConversion(v => v.Value, s => PhoneNumber.Create(s))
            .HasMaxLength(11)
            .IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();

        // uint + IsRowVersion → coluna de sistema xmin do PostgreSQL (concorrência otimista, regra C7).
        builder.Property(c => c.Version).IsRowVersion();

        builder.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => new { c.UserId, c.Email }).IsUnique().HasDatabaseName(UniqueEmailIndex);
        builder.HasIndex(c => new { c.UserId, c.Phone }).IsUnique().HasDatabaseName(UniquePhoneIndex);
    }
}
