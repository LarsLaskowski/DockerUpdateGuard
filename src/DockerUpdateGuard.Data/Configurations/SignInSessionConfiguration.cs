using DockerUpdateGuard.Data.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DockerUpdateGuard.Data.Configurations;

/// <summary>
/// Mapping for <see cref="SignInSession"/>
/// </summary>
public class SignInSessionConfiguration : IEntityTypeConfiguration<SignInSession>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<SignInSession> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("SignInSessions");

        builder.HasKey(entity => entity.Key);

        builder.Property(entity => entity.Key)
               .HasMaxLength(64)
               .IsRequired();

        builder.Property(entity => entity.ProtectedTicket)
               .IsRequired();

        builder.Property(entity => entity.ExpiresAtUtc)
               .IsRequired();

        builder.HasIndex(entity => entity.ExpiresAtUtc);
    }

    #endregion // IEntityTypeConfiguration
}