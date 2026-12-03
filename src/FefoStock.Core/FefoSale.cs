namespace FefoStock.Core;

public record BatchAllocation(int BatchId, DateOnly ExpiryDate, int Quantity);

public record SaleResult(Product Product, IReadOnlyList<BatchAllocation> Allocations);

public static class FefoSale
{
    // A batch is sellable through its expiry date (inclusive).
    public static SaleResult Sell(IEnumerable<Product> products, string barcode, int quantity, DateOnly today)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        var product = products.FirstOrDefault(p => p.Barcode == barcode)
            ?? throw new ProductNotFoundException(barcode);

        var candidates = product.Batches
            .Where(b => b.ExpiryDate >= today && b.Quantity > 0)
            .OrderBy(b => b.ExpiryDate)
            .ThenBy(b => b.Id)
            .ToList();

        var available = candidates.Sum(b => b.Quantity);
        if (available < quantity)
            throw new InsufficientStockException(quantity, available);

        // Stock is verified above, so deductions below cannot fail halfway.
        var allocations = new List<BatchAllocation>();
        var remaining = quantity;
        foreach (var batch in candidates)
        {
            if (remaining == 0) break;
            var take = Math.Min(batch.Quantity, remaining);
            batch.Deduct(take);
            allocations.Add(new BatchAllocation(batch.Id, batch.ExpiryDate, take));
            remaining -= take;
        }

        return new SaleResult(product, allocations);
    }
}
