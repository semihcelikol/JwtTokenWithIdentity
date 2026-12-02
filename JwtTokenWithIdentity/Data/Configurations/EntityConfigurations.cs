using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JwtTokenWithIdentity.Data.Configurations;

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder) =>
        builder.Property(user => user.FullName).HasMaxLength(ApplicationUser.FullNameMaxLength).IsRequired();
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");
        builder.HasKey(token => token.Id);
        builder.Property(token => token.TokenHash).HasMaxLength(RefreshToken.TokenHashLength).IsFixedLength().IsUnicode(false);

        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasIndex(token => token.UserId);
        builder.HasIndex(token => token.ExpiresAt);

        builder.HasOne<ApplicationUser>()
               .WithMany()
               .HasForeignKey(token => token.UserId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.Property(product => product.Name).HasMaxLength(Product.NameMaxLength).IsRequired();
        builder.Property(product => product.UnitPrice).HasPrecision(18, 2);
        builder.HasIndex(product => product.Name).IsUnique();

        builder.HasData(
            new Product { Id = 1, Name = "Keyboard", UnitPrice = 49.90m },
            new Product { Id = 2, Name = "Mouse", UnitPrice = 19.90m },
            new Product { Id = 3, Name = "Monitor", UnitPrice = 189.00m });
    }
}
