using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Application.Auth;
using WorkOrders.Application.Customers;
using WorkOrders.Application.Technicians;

namespace WorkOrders.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, TimeZoneInfo companyTimeZone)
    {
        services.AddSingleton(provider => new CompanyTime(provider.GetRequiredService<TimeProvider>(), companyTimeZone));

        services.AddScoped<LoginHandler>();
        services.AddScoped<GetCurrentUserHandler>();
        services.AddScoped<CheckSessionHandler>();
        services.AddScoped<GetTechniciansHandler>();

        services.AddScoped<GetCustomersHandler>();
        services.AddScoped<GetCustomerHandler>();
        services.AddScoped<CreateCustomerHandler>();
        services.AddScoped<UpdateCustomerHandler>();
        services.AddScoped<ArchiveCustomerHandler>();

        return services;
    }
}
