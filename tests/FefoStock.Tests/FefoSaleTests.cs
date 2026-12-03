using FefoStock.Core;

namespace FefoStock.Tests;

public class FefoSaleTests
{
    private static readonly DateOnly Today = new(2030, 6, 15);

    private static Product MakeProduct(string barcode, params (int Id, int DaysToExpiry, int Qty)[] batches) => new()
    {
        Id = 1,
        Barcode = barcode,
        Batches = batches
            .Select(b => new ProductBatch { Id = b.Id, ProductId = 1, ExpiryDate = Today.AddDays(b.DaysToExpiry), Quantity = b.Qty })
            .ToList(),
    };

    [Fact]
    public void Matches_product_by_barcode()
    {
        var milk = MakeProduct("111", (1, 5, 10));
        var juice = MakeProduct("222", (2, 5, 10));
        juice.Id = 2;

        var result = FefoSale.Sell([milk, juice], "222", 1, Today);

        Assert.Same(juice, result.Product);
        Assert.Equal(10, milk.Batches[0].Quantity);
    }

    [Fact]
    public void Unknown_barcode_throws_not_found()
    {
        Assert.Throws<ProductNotFoundException>(() => FefoSale.Sell([MakeProduct("111", (1, 5, 10))], "999", 1, Today));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Non_positive_quantity_is_rejected(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FefoSale.Sell([MakeProduct("111", (1, 5, 10))], "111", quantity, Today));
    }

    [Fact]
    public void Takes_from_earliest_expiry_first()
    {
        var p = MakeProduct("111", (1, 20, 10), (2, 5, 10));

        var result = FefoSale.Sell([p], "111", 4, Today);

        Assert.Equal([new BatchAllocation(2, Today.AddDays(5), 4)], result.Allocations);
        Assert.Equal(10, p.Batches.Single(b => b.Id == 1).Quantity);
        Assert.Equal(6, p.Batches.Single(b => b.Id == 2).Quantity);
    }

    [Fact]
    public void Skips_expired_batches()
    {
        var p = MakeProduct("111", (1, -1, 50), (2, 5, 10));

        var result = FefoSale.Sell([p], "111", 3, Today);

        Assert.Equal(2, result.Allocations.Single().BatchId);
        Assert.Equal(50, p.Batches.Single(b => b.Id == 1).Quantity);
    }

    [Fact]
    public void Batch_expiring_today_is_still_sellable()
    {
        var p = MakeProduct("111", (1, 0, 5));

        var result = FefoSale.Sell([p], "111", 5, Today);

        Assert.Equal(1, result.Allocations.Single().BatchId);
    }

    [Fact]
    public void Splits_sale_across_batches_in_expiry_order()
    {
        var p = MakeProduct("111", (1, 30, 10), (2, 2, 3), (3, 10, 4));

        var result = FefoSale.Sell([p], "111", 9, Today);

        Assert.Equal(
            [new BatchAllocation(2, Today.AddDays(2), 3), new BatchAllocation(3, Today.AddDays(10), 4), new BatchAllocation(1, Today.AddDays(30), 2)],
            result.Allocations);
        Assert.Equal([8, 0, 0], new[] { 1, 2, 3 }.Select(id => p.Batches.Single(b => b.Id == id).Quantity));
    }

    [Fact]
    public void Equal_expiry_is_broken_by_ascending_batch_id()
    {
        var p = MakeProduct("111", (7, 5, 2), (3, 5, 2), (5, 5, 2));

        var result = FefoSale.Sell([p], "111", 5, Today);

        Assert.Equal([3, 5, 7], result.Allocations.Select(a => a.BatchId));
        Assert.Equal([2, 2, 1], result.Allocations.Select(a => a.Quantity));
    }

    [Fact]
    public void Insufficient_stock_throws_and_changes_nothing()
    {
        var p = MakeProduct("111", (1, 2, 3), (2, 9, 4), (3, -5, 100));

        var ex = Assert.Throws<InsufficientStockException>(() => FefoSale.Sell([p], "111", 8, Today));

        Assert.Contains("7", ex.Message);
        Assert.Equal([3, 4, 100], p.Batches.Select(b => b.Quantity));
        Assert.All(p.Batches, b => Assert.Equal(0, b.Version));
    }

    [Fact]
    public void Deduct_reduces_quantity_and_bumps_version()
    {
        var batch = new ProductBatch { Quantity = 5 };

        batch.Deduct(2);

        Assert.Equal(3, batch.Quantity);
        Assert.Equal(1, batch.Version);
    }
}
