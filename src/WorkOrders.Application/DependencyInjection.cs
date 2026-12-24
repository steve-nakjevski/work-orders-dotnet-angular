using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Application.Auth;
using WorkOrders.Application.Technicians;

namespace WorkOrders.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<LoginHandler>();
        services.AddScoped<GetCurrentUserHandler>();
        services.AddScoped<CheckSessionHandler>();
        services.AddScoped<GetTechniciansHandler>();

        return services;
    }
}
