using System.Net;
using System.Net.Http.Json;
using FefoStock.Api;
using FefoStock.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FefoStock.Tests;

public class SalesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private record BatchDto(int Id, DateOnly ExpiryDate, int Quantity);
    private record ProductDto(string Barcode, string Name, int AvailableStock, List<BatchDto> Batches);
    private record AllocationDto(int BatchId, DateOnly ExpiryDate, int Quantity);
    private record SaleDto(int SaleId, string Barcode, int Quantity, List<AllocationDto> Allocations);

    private readonly HttpClient _client = factory.CreateClient();

    private Task<HttpResponseMessage> Sell(string barcode, int quantity) =>
        _client.PostAsJsonAsync("/api/sales", new { barcode, quantity });

    private Task<List<int>> Quantities(string barcode) => factory.WithDb(db =>
        db.Products.Where(p => p.Barcode == barcode).SelectMany(p => p.Batches)
            .OrderBy(b => b.Id).Select(b => b.Quantity).ToListAsync());

    [Fact]
    public async Task Seeded_catalog_is_listed()
    {
        var products = await _client.GetFromJsonAsync<List<ProductDto>>("/api/products");

        Assert.NotEmpty(products!);
        Assert.All(products!, p => Assert.NotEmpty(p.Batches));
    }

    [Fact]
    public async Task Product_is_found_by_barcode_with_available_stock_excluding_expired()
    {
        var barcode = await factory.SeedProduct((-1, 40), (5, 7), (9, 3));

        var product = await _client.GetFromJsonAsync<ProductDto>($"/api/products/{barcode}");

        Assert.Equal(barcode, product!.Barcode);
        Assert.Equal(10, product.AvailableStock);
        Assert.Equal(3, product.Batches.Count);
    }

    [Fact]
    public async Task Unknown_barcode_returns_404()
    {
        var response = await _client.GetAsync("/api/products/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Valid_sale_deducts_from_earliest_batch_and_records_sale()
    {
        var barcode = await factory.SeedProduct((20, 10), (5, 10));

        var response = await Sell(barcode, 4);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var sale = (await response.Content.ReadFromJsonAsync<SaleDto>())!;
        Assert.Equal(4, sale.Allocations.Single().Quantity);
        Assert.Equal([10, 6], await Quantities(barcode));
        Assert.Equal(4, await factory.WithDb(db => db.Sales.Where(s => s.Id == sale.SaleId).Select(s => s.Quantity).SingleAsync()));
    }

    [Fact]
    public async Task Sale_skips_expired_batch()
    {
        var barcode = await factory.SeedProduct((-2, 50), (5, 10));

        var response = await Sell(barcode, 3);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([50, 7], await Quantities(barcode));
    }

    [Fact]
    public async Task Sale_is_split_across_batches()
    {
        var barcode = await factory.SeedProduct((3, 2), (6, 5), (30, 10));

        var response = await Sell(barcode, 4);

        var sale = (await response.Content.ReadFromJsonAsync<SaleDto>())!;
        Assert.Equal([2, 2], sale.Allocations.Select(a => a.Quantity));
        Assert.Equal([0, 3, 10], await Quantities(barcode));
    }

    [Fact]
    public async Task Insufficient_stock_returns_409_and_rolls_everything_back()
    {
        var barcode = await factory.SeedProduct((3, 2), (6, 3), (-4, 100));

        var response = await Sell(barcode, 6);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("StackTrace", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(" at ", body);
        Assert.Equal([2, 3, 100], await Quantities(barcode));
        Assert.Equal(0, await factory.WithDb(db => db.Sales.CountAsync(s => db.Products.Any(p => p.Barcode == barcode && p.Id == s.ProductId))));
    }

    [Fact]
    public async Task Sale_of_unknown_barcode_returns_404()
    {
        var response = await Sell("does-not-exist", 1);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("1234", 0)]
    [InlineData("1234", -1)]
    [InlineData("  ", 1)]
    public async Task Invalid_sale_request_returns_400(string barcode, int quantity)
    {
        var response = await Sell(barcode, quantity);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Two_parallel_registers_selling_last_unit_get_one_200_and_one_409()
    {
        var barcode = await factory.SeedProduct((10, 1));

        var responses = await Task.WhenAll(Sell(barcode, 1), Sell(barcode, 1));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
        Assert.Equal([0], await Quantities(barcode));
    }

    [Fact]
    public async Task Stale_batch_write_is_rejected_by_concurrency_token()
    {
        var barcode = await factory.SeedProduct((10, 1));
        using var scopeA = factory.Services.CreateScope();
        using var scopeB = factory.Services.CreateScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<FefoDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<FefoDbContext>();
        var batchA = await dbA.Products.Where(p => p.Barcode == barcode).SelectMany(p => p.Batches).SingleAsync();
        var batchB = await dbB.Products.Where(p => p.Barcode == barcode).SelectMany(p => p.Batches).SingleAsync();

        batchA.Deduct(1);
        batchB.Deduct(1);
        await dbA.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync());
        Assert.Equal([0], await Quantities(barcode));
    }

    [Fact]
    public async Task Negative_stock_is_rejected_by_database()
    {
        var barcode = await factory.SeedProduct((10, 1));

        await Assert.ThrowsAsync<DbUpdateException>(() => factory.WithDb(async db =>
        {
            var batch = await db.Products.Where(p => p.Barcode == barcode).SelectMany(p => p.Batches).SingleAsync();
            batch.Quantity = -1;
            await db.SaveChangesAsync();
            return 0;
        }));
    }
}
