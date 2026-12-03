namespace FefoStock.Core;

public class Product
{
    public int Id { get; set; }
    public string Barcode { get; set; } = "";
    public string Name { get; set; } = "";
    public List<ProductBatch> Batches { get; set; } = [];
}

public class ProductBatch
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public DateOnly ExpiryDate { get; set; }
    public int Quantity { get; set; }

    // Concurrency token: bumped on every stock change so a stale writer is detected.
    public int Version { get; set; }

    public void Deduct(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quantity, Quantity);
        Quantity -= quantity;
        Version++;
    }
}

public class Sale
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public DateTime SoldAt { get; set; }
}
