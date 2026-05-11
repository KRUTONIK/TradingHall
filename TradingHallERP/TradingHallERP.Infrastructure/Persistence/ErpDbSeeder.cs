using TradingHallERP.Application.Abstractions;
using TradingHallERP.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace TradingHallERP.Infrastructure.Persistence;

public sealed class ErpDbSeeder
{
    private readonly ErpDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;

    public ErpDbSeeder(ErpDbContext dbContext, IPasswordHasher passwordHasher)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.EnsureCreatedAsync(cancellationToken);

        if (!await _dbContext.Cashiers.AnyAsync(cancellationToken))
        {
            _dbContext.Cashiers.AddRange(
                new Cashier
                {
                    Name = "Кассир 1",
                    Login = "cashier",
                    PasswordHash = _passwordHasher.Hash("cashier123"),
                    Role = "Cashier",
                    CreatedAt = DateTime.UtcNow
                },
                new Cashier
                {
                    Name = "Менеджер 1",
                    Login = "manager",
                    PasswordHash = _passwordHasher.Hash("manager123"),
                    Role = "Manager",
                    CreatedAt = DateTime.UtcNow
                });
        }

        if (!await _dbContext.Categories.AnyAsync(cancellationToken))
        {
            var dairy = new Category { Name = "Молочные продукты", CreatedAt = DateTime.UtcNow };
            var bakery = new Category { Name = "Выпечка", CreatedAt = DateTime.UtcNow };

            _dbContext.Categories.AddRange(dairy, bakery);
            await _dbContext.SaveChangesAsync(cancellationToken);

            _dbContext.Products.AddRange(
                new Product { Name = "Молоко 3.2%", CategoryId = dairy.Id, Price = 95m, CreatedAt = DateTime.UtcNow },
                new Product { Name = "Сыр", CategoryId = dairy.Id, Price = 320m, CreatedAt = DateTime.UtcNow },
                new Product { Name = "Хлеб", CategoryId = bakery.Id, Price = 55m, CreatedAt = DateTime.UtcNow },
                new Product { Name = "Круассан", CategoryId = bakery.Id, Price = 120m, CreatedAt = DateTime.UtcNow });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
