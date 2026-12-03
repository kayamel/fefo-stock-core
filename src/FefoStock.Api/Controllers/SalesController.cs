using System.ComponentModel.DataAnnotations;
using FefoStock.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FefoStock.Api.Controllers;

public record SaleRequest([Required] string Barcode, [Range(1, int.MaxValue)] int Quantity);

public record SaleResponse(int SaleId, string Barcode, int Quantity, IReadOnlyList<BatchAllocation> Allocations);

[ApiController]
[Route("api/sales")]
public class SalesController(FefoDbContext db) : ControllerBase
{
    // Batch deductions and the Sale row share one SaveChanges transaction; a stale batch version aborts all of it.
    [HttpPost]
    public async Task<SaleResponse> Create(SaleRequest request, CancellationToken ct)
    {
        var barcode = request.Barcode.Trim();
        var products = await db.Products.Include(p => p.Batches).Where(p => p.Barcode == barcode).ToListAsync(ct);

        var result = FefoSale.Sell(products, barcode, request.Quantity, DateOnly.FromDateTime(DateTime.UtcNow));

        var sale = new Sale { ProductId = result.Product.Id, Quantity = request.Quantity, SoldAt = DateTime.UtcNow };
        db.Sales.Add(sale);
        await db.SaveChangesAsync(ct);

        return new SaleResponse(sale.Id, barcode, sale.Quantity, result.Allocations);
    }
}
