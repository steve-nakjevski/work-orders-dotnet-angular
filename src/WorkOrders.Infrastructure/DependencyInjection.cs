using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WorkOrders.Application;
using WorkOrders.Application.Auth;
using WorkOrders.Application.Reports;
using WorkOrders.Application.WorkOrders;
using WorkOrders.Infrastructure.Excel;
using WorkOrders.Infrastructure.Identity;
using WorkOrders.Infrastructure.Persistence;
using WorkOrders.Infrastructure.Reports;
using WorkOrders.Infrastructure.Seeding;

namespace WorkOrders.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, IConfiguration configuration)
    {
        services.AddNpgsqlDataSource(connectionString);
        services.AddDbContext<AppDbContext>((provider, options) =>
            options.UseNpgsql(
                provider.GetRequiredService<NpgsqlDataSource>(),

                // An order is loaded with its lines, notes and history. As one query that is every line
                // times every note times every history row. Split, it is one small query per list.
                npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());

        // Identity is used for the password hash and the lockout only. The cookie is set up in the Api project.
        services
            .AddIdentityCore<LoginAccount>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Lockout.MaxFailedAccessAttempts = configuration.GetValue("Login:MaxFailedAttempts", 5);
                options.Lockout.DefaultLockoutTimeSpan =
                    TimeSpan.FromMinutes(configuration.GetValue("Login:LockoutMinutes", 15));
            })
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<ICredentialCheck, IdentityCredentialCheck>();
        services.AddScoped<SampleDataSeeder>();
        services.AddSingleton<IWorkOrderExporter, ExcelWorkOrderExporter>();
        services.AddScoped<IMonthlyReportQuery, MonthlyReportQuery>();

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", timeout: TimeSpan.FromSeconds(3));

        return services;
    }
}
