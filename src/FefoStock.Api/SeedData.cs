using FefoStock.Core;

namespace FefoStock.Api;

public static class SeedData
{
    public static void Apply(FefoDbContext db)
    {
        if (db.Products.Any()) return;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        ProductBatch Batch(int daysToExpiry, int quantity) =>
            new() { ExpiryDate = today.AddDays(daysToExpiry), Quantity = quantity };

        db.Products.AddRange(
            new Product { Barcode = "8690000000011", Name = "Günlük Süt 1L", Batches = [Batch(-3, 10), Batch(2, 5), Batch(7, 20)] },
            new Product { Barcode = "8690000000028", Name = "Süzme Yoğurt 500g", Batches = [Batch(5, 12), Batch(5, 8), Batch(15, 30)] },
            new Product { Barcode = "8690000000035", Name = "Ayran 1L", Batches = [Batch(30, 1)] });
        db.SaveChanges();
    }
}
