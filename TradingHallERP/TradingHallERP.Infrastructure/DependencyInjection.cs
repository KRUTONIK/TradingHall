using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Services;
using TradingHallERP.Infrastructure.Messaging;
using TradingHallERP.Infrastructure.Persistence;
using TradingHallERP.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TradingHallERP.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddErpInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ErpDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("ErpDb")));

        services.AddScoped<IErpDbContext>(sp => sp.GetRequiredService<ErpDbContext>());
        services.AddScoped<AuthService>();
        services.AddScoped<WorkstationService>();
        services.AddScoped<GiftCertificateService>();
        services.AddScoped<SalesWorkflowService>();

        services.AddSingleton(new RabbitMqSettings
        {
            Host = configuration["RabbitMq:Host"] ?? "localhost",
            Username = configuration["RabbitMq:Username"] ?? "guest",
            Password = configuration["RabbitMq:Password"] ?? "guest"
        });

        services.AddSingleton<IPasswordHasher, Sha256PasswordHasher>();
        services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();
        services.AddSingleton<IQueueProvisioner, RabbitMqQueueProvisioner>();
        services.AddSingleton<IRequestCoordinator, RequestCoordinator>();
        services.AddHostedService<LoyaltyReplyConsumer>();
        services.AddHostedService<DesktopCalculationConsumer>();
        services.AddScoped<ErpDbSeeder>();

        return services;
    }
}
