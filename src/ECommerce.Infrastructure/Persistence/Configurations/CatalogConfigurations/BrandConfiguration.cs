using ECommerce.Domain.Entities.CatalogEntities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace ECommerce.Infrastructure.Persistence.Configurations.CatalogConfigurations
{
    public class BrandConfiguration : IEntityTypeConfiguration<Brand>
    {
        public void Configure(EntityTypeBuilder<Brand> builder)
        {
            builder.HasKey(b => b.Id);

            builder.Property(b => b.Name)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(b => b.Description)
                .HasMaxLength(500);

            builder.Property(b => b.LogoUrl)
                .HasMaxLength(2048);

            builder.Property(b => b.LogoPublicId)
                .HasMaxLength(255);

            builder.Property(b => b.IsActive)
                .IsRequired();

            // Prevent duplicate names among non-deleted brands
            builder.HasIndex(b => b.Name)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0");

            builder.Property(b => b.RowVersion)
                .IsRowVersion();

            // Brand - Products relationship
            builder.HasMany(b => b.Products)
                .WithOne(p => p.Brand)
                .HasForeignKey(p => p.BrandId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
