using FefoStock.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FefoStock.Api.Controllers;

public record BatchResponse(int Id, DateOnly ExpiryDate, int Quantity);

public record ProductResponse(string Barcode, string Name, int AvailableStock, List<BatchResponse> Batches);

[ApiController]
[Route("api/products")]
public class ProductsController(FefoDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<List<ProductResponse>> GetAll(CancellationToken ct) =>
        (await db.Products.AsNoTracking().Include(p => p.Batches).OrderBy(p => p.Name).ToListAsync(ct))
            .Select(ToResponse).ToList();

    [HttpGet("{barcode}")]
    public async Task<ProductResponse> GetByBarcode(string barcode, CancellationToken ct) =>
        ToResponse(await db.Products.AsNoTracking().Include(p => p.Batches).SingleOrDefaultAsync(p => p.Barcode == barcode, ct)
            ?? throw new ProductNotFoundException(barcode));

    private static ProductResponse ToResponse(Product p)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new ProductResponse(
            p.Barcode,
            p.Name,
            p.Batches.Where(b => b.ExpiryDate >= today).Sum(b => b.Quantity),
            p.Batches.OrderBy(b => b.ExpiryDate).ThenBy(b => b.Id).Select(b => new BatchResponse(b.Id, b.ExpiryDate, b.Quantity)).ToList());
    }
}
