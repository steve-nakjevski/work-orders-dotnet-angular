using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Application.Auth;
using WorkOrders.Application.Customers;
using WorkOrders.Application.Dashboard;
using WorkOrders.Application.Reports;
using WorkOrders.Application.Technicians;
using WorkOrders.Application.WorkOrders;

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

        services.AddScoped<WorkOrderSearch>();
        services.AddScoped<GetWorkOrdersHandler>();
        services.AddScoped<ExportWorkOrdersHandler>();
        services.AddScoped<GetWorkOrderHandler>();
        services.AddScoped<GetDashboardHandler>();
        services.AddScoped<GetMonthlyReportHandler>();
        services.AddScoped<WorkOrderChanges>();
        services.AddScoped<CreateWorkOrderHandler>();
        services.AddScoped<UpdateWorkOrderHandler>();
        services.AddScoped<AssignWorkOrderHandler>();
        services.AddScoped<ChangeStatusHandler>();
        services.AddScoped<AddNoteHandler>();
        services.AddScoped<AddLineHandler>();
        services.AddScoped<UpdateLineHandler>();
        services.AddScoped<RemoveLineHandler>();

        return services;
    }
}
