using Budgetplus.Accounts.Domain.Profiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Budgetplus.Accounts.Infrastructure.Persistence.Configurations;

/// <summary>PRF-1: um perfil por pessoa; a chave e o dono (o <c>UserDataEraser</c> apaga pela coluna de dono).</summary>
internal sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("user_profiles");

        builder.HasKey(p => p.OwnerUserId);
        builder.Property(p => p.OwnerUserId).HasColumnName("owner_user_id").ValueGeneratedNever();

        builder.Property(p => p.FullName).HasColumnName("full_name").HasMaxLength(UserProfile.FullNameMaxLength);
        builder.Property(p => p.Cpf).HasColumnName("cpf").HasMaxLength(Cpf.Length).IsFixedLength();
        builder.Property(p => p.DefaultCurrency).HasColumnName("default_currency").HasMaxLength(3).IsRequired();
        builder.Property(p => p.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(p => p.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
    }
}
