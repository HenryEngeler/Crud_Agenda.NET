using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agenda.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public const string UniqueEmailIndex = "ix_users_email";

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(u => u.Id);
        builder.Ignore(u => u.DomainEvents);

        builder.Property(u => u.Name)
            .HasConversion(v => v.Value, s => PersonName.Create(s))
            .HasMaxLength(PersonName.MaxLength)
            .IsRequired();

        builder.Property(u => u.Email)
            .HasConversion(v => v.Value, s => EmailAddress.Create(s))
            .HasMaxLength(EmailAddress.MaxLength)
            .IsRequired();

        builder.Property(u => u.PasswordHash).IsRequired();
        builder.Property(u => u.CreatedAt).IsRequired();

        builder.HasIndex(u => u.Email).IsUnique().HasDatabaseName(UniqueEmailIndex);
    }
}
