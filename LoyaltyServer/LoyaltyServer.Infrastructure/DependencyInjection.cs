using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Infrastructure.Concurrency;
using LoyaltyServer.Infrastructure.Health;
using LoyaltyServer.Infrastructure.Http;
using LoyaltyServer.Infrastructure.Messaging;
using LoyaltyServer.Infrastructure.Persistence;
using LoyaltyServer.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LoyaltyServer.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddLoyaltyInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<LoyaltyDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("LoyaltyDb")));

        services.AddScoped<ILoyaltyDbContext>(sp => sp.GetRequiredService<LoyaltyDbContext>());
        services.AddSingleton<InProcessCustomerBalanceLockRegistry>();
        services.AddScoped<ICustomerBalanceLock, PostgresCustomerBalanceLock>();
        services.AddScoped<AuthService>();
        services.AddScoped<CustomerService>();
        services.AddScoped<OfferService>();
        services.AddScoped<ReportsService>();
        services.AddScoped<TerminalService>();
        services.AddScoped<DesktopGatewayService>();
        services.AddScoped<LoyaltyWorkflowService>();
        services.AddScoped<LoyaltyDbSeeder>();
        services.AddScoped<LoyaltyReadinessService>();

        services.AddSingleton<IPasswordHasher, Sha256PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddHttpClient<ITradingHallErpClient, TradingHallErpClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Erp:BaseUrl"] ?? "http://localhost:8081");
        });

        services.AddHttpClient<ILoyaltySmsService, LoyaltySmsServiceClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Sms:BaseUrl"] ?? "http://localhost:8084");
        });

        services.AddSingleton(new RabbitMqSettings
        {
            Host = configuration["RabbitMq:Host"] ?? "localhost",
            Username = configuration["RabbitMq:Username"] ?? "guest",
            Password = configuration["RabbitMq:Password"] ?? "guest"
        });

        services.AddSingleton<RabbitMqPublisher>();
        services.AddScoped<IMessagePublisher, OutboxMessagePublisher>();
        services.AddHostedService<LoyaltyCommandConsumer>();
        services.AddHostedService<OutboxMessageDispatcher>();

        return services;
    }
}
