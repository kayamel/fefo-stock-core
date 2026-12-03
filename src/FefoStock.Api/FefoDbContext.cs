using FefoStock.Core;
using Microsoft.EntityFrameworkCore;

namespace FefoStock.Api;

public class FefoDbContext(DbContextOptions<FefoDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductBatch> ProductBatches => Set<ProductBatch>();
    public DbSet<Sale> Sales => Set<Sale>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasIndex(p => p.Barcode).IsUnique();

        modelBuilder.Entity<ProductBatch>(b =>
        {
            b.Property(x => x.Version).IsConcurrencyToken();
            b.ToTable(t => t.HasCheckConstraint("CK_ProductBatch_Quantity", "Quantity >= 0"));
        });

        modelBuilder.Entity<Sale>().HasOne<Product>().WithMany().HasForeignKey(s => s.ProductId);
    }
}
