using TradingHallERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace TradingHallERP.Api.Controllers;

[ApiController]
[Authorize(Roles = "Cashier,Manager")]
[Route("api/products")]
public sealed class ProductsController : ControllerBase
{
    private readonly ErpDbContext _dbContext;
    private readonly IConfiguration _configuration;

    public ProductsController(ErpDbContext dbContext, IConfiguration configuration)
    {
        _dbContext = dbContext;
        _configuration = configuration;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var data = await _dbContext.Products
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .ToListAsync(cancellationToken);

        return Ok(data);
    }

    [HttpGet("by-barcode/{barcode}")]
    public async Task<IActionResult> GetByBarcode(string barcode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return BadRequest(new { error = "Штрихкод не указан" });
        }

        var normalizedBarcode = barcode.Trim();
        var product = await _dbContext.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => !x.IsDeleted && x.Barcode == normalizedBarcode,
                cancellationToken);

        if (product is null)
        {
            return NotFound(new { error = $"Товар со штрихкодом {normalizedBarcode} не найден" });
        }

        return Ok(product);
    }

    [AllowAnonymous]
    [HttpGet("sync")]
    public async Task<IActionResult> GetForSync(CancellationToken cancellationToken)
    {
        var sharedKey = Request.Headers["X-Internal-Key"].FirstOrDefault();
        if (!string.Equals(sharedKey, _configuration["InternalApi:SharedKey"], StringComparison.Ordinal))
        {
            return Unauthorized(new { code = "invalid_internal_key", message = "Некорректный внутренний ключ." });
        }

        var data = await _dbContext.Products
            .AsNoTracking()
            .OrderBy(x => x.Id)
            .Select(x => new
            {
                id = x.Id,
                name = x.Name,
                barcode = x.Barcode,
                price = x.Price,
                unit = "pcs",
                isWeighted = false,
                isActive = !x.IsDeleted,
                updatedAt = x.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(data);
    }
}
