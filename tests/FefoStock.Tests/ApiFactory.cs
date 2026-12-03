using FefoStock.Api;
using FefoStock.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace FefoStock.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"fefo-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath}");

    public async Task<T> WithDb<T>(Func<FefoDbContext, Task<T>> work)
    {
        using var scope = Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<FefoDbContext>());
    }

    // Each batch is (days until expiry, quantity); a negative value means already expired.
    public Task<string> SeedProduct(params (int DaysToExpiry, int Quantity)[] batches) => WithDb(async db =>
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var barcode = Guid.NewGuid().ToString("N");
        db.Products.Add(new Product
        {
            Barcode = barcode,
            Name = "Test product",
            Batches = batches.Select(b => new ProductBatch { ExpiryDate = today.AddDays(b.DaysToExpiry), Quantity = b.Quantity }).ToList(),
        });
        await db.SaveChangesAsync();
        return barcode;
    });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }
}
