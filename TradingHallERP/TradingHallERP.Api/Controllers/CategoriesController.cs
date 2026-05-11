using TradingHallERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace TradingHallERP.Api.Controllers;

[ApiController]
[Authorize(Roles = "Cashier,Manager")]
[Route("api/categories")]
public sealed class CategoriesController : ControllerBase
{
    private readonly ErpDbContext _dbContext;

    public CategoriesController(ErpDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var data = await _dbContext.Categories
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .ToListAsync(cancellationToken);

        return Ok(data);
    }
}
