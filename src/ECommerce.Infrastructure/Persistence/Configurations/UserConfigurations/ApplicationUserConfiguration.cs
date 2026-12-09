using ECommerce.Infrastructure.Identity;
using ECommerce.Infrastructure.Persistence.ValueGenerators;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ECommerce.Infrastructure.Persistence.Configurations.UserConfigurations
{
    public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
    {
        public void Configure(EntityTypeBuilder<ApplicationUser> builder)
        {
            builder.Property(au=>au.Id)
                .ValueGeneratedOnAdd()
                .HasValueGenerator<GuidV7ValueGenerator>();

            builder.Property(au => au.FirstName)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(au => au.LastName)
                .IsRequired()
               .HasMaxLength(100);

            builder.Property(u => u.CreatedAt)
                .IsRequired()
                .HasDefaultValueSql("GETUTCDATE()");
        }

    }
}
