using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Identity;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Infrastructure.Seeding;

/// <summary>
/// Fills an empty database with invented data for Development and Demo.
/// The orders are built with the same methods the app uses, so the sample data can't break a rule.
/// </summary>
internal sealed class SampleDataSeeder(
    AppDbContext db, UserManager<LoginAccount> accounts, TimeProvider time, IHostEnvironment environment)
{
    /// <summary>The password of every sample login. It opens nothing but sample data.</summary>
    public const string DemoPassword = "Demo-1234";

    private const int OrderCount = 300;
    private const int CustomerCount = 40;
    private const int ArchivedCustomers = 3;
    private const int DaysBack = 365;

    // A fixed seed gives the same data on every run. Only the dates move, because they count back from today.
    private readonly Random _random = new(4711);

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        // The sample logins share one known password, so they must never reach a real installation.
        if (!environment.IsDevelopmentOrDemo())
        {
            throw new InvalidOperationException("Sample data is only for the Development and Demo environments.");
        }

        if (await db.DomainUsers.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var managers = await AddUsersAsync(SampleCatalog.Managers, Role.Manager, cancellationToken);
        var technicians = await AddUsersAsync(SampleCatalog.Technicians, Role.Technician, cancellationToken);

        var customers = Enumerable.Range(0, CustomerCount).Select(NewCustomer).ToList();
        db.Customers.AddRange(customers);
        await db.SaveChangesAsync(cancellationToken);

        var createdDates = Enumerable.Range(0, OrderCount)
            .Select(_ => now.AddMinutes(-_random.Next(1, DaysBack * 24 * 60)))
            .Order()
            .ToList();
        var longTitleAt = OrderCount - 20;

        for (var index = 0; index < OrderCount; index++)
        {
            var order = NewOrder(
                createdDates[index], now, Pick(customers), managers, technicians, withLongTitle: index == longTitleAt);

            // One save for each order. In one batch the database would hand out the numbers
            // in an order of its own, and they should follow the creation dates.
            db.WorkOrders.Add(order);
            await db.SaveChangesAsync(cancellationToken);
        }

        // Archived last, because an archived customer can't get a new order.
        foreach (var customer in customers.Take(ArchivedCustomers))
        {
            customer.Archive();
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<List<User>> AddUsersAsync(SampleLogin[] logins, Role role, CancellationToken cancellationToken)
    {
        var users = logins
            .Select(login => new User(Guid.CreateVersion7(), login.DisplayName, role, isActive: true))
            .ToList();
        db.DomainUsers.AddRange(users);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var (user, login) in users.Zip(logins))
        {
            var account = new LoginAccount { Id = user.Id, UserName = login.Email, Email = login.Email };
            var created = await accounts.CreateAsync(account, DemoPassword);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"The sample login could not be created: {string.Join(" ", created.Errors.Select(error => error.Code))}");
            }
        }

        return users;
    }

    private Customer NewCustomer(int index)
    {
        var isBusiness = index < SampleCatalog.Businesses.Length;
        var name = isBusiness
            ? SampleCatalog.Businesses[index]
            : SampleCatalog.People[index - SampleCatalog.Businesses.Length];

        var mailName = name.ToLowerInvariant().Replace(". ", " ").Replace(' ', '.');
        var email = index % 5 == 4 ? null : isBusiness ? $"office@{mailName}.example.com" : $"{mailName}@example.com";
        var address = index % 7 == 6
            ? null
            : $"{Pick(SampleCatalog.Streets)} {_random.Next(1, 120)}, {Pick(SampleCatalog.Cities)}";

        return new Customer(name, $"030 5550 {100 + index}", email, address);
    }

    private WorkOrder NewOrder(
        DateTimeOffset createdAt,
        DateTimeOffset now,
        Customer customer,
        List<User> managers,
        List<User> technicians,
        bool withLongTitle)
    {
        var appliance = withLongTitle ? SampleCatalog.Appliances[0] : Pick(SampleCatalog.Appliances);
        var title = withLongTitle ? SampleCatalog.LongTitle : Pick(appliance.Problems);
        var manager = Pick(managers);
        DateOnly? dueDate = _random.Next(100) < 15
            ? null
            : DateOnly.FromDateTime(createdAt.UtcDateTime).AddDays(_random.Next(2, 15));

        var order = Must(WorkOrder.Create(
            customer, title, Pick(SampleCatalog.Descriptions), Pick(appliance.Models),
            Pick(Enum.GetValues<Priority>()), dueDate, manager, createdAt));

        // Each step happens a while after the one before, and never in the future.
        var age = now - createdAt;
        var longestStep = Math.Clamp((int)(age.TotalMinutes / 8), 31, 36 * 60);
        var at = createdAt;
        DateTimeOffset Later()
        {
            at = at.AddMinutes(_random.Next(30, longestStep));
            return at = at > now ? now : at;
        }

        var target = PickStatus(age.TotalDays);
        var cancelAfter = _random.Next(3);
        void Cancel() =>
            Must(order.ChangeStatus(StatusAction.Cancel, Pick(SampleCatalog.CancelReasons), manager, Later()));

        if (target == WorkOrderStatus.New)
        {
            return order;
        }

        if (target == WorkOrderStatus.Cancelled && cancelAfter == 0)
        {
            Cancel();
            return order;
        }

        var technician = Pick(technicians);
        Must(order.Assign(technician, manager, Later()));
        if (target == WorkOrderStatus.Assigned)
        {
            return order;
        }

        if (target == WorkOrderStatus.Cancelled && cancelAfter == 1)
        {
            Cancel();
            return order;
        }

        Must(order.ChangeStatus(StatusAction.Start, null, technician, Later()));
        if (_random.Next(100) < 35)
        {
            Must(order.AddNote(Pick(SampleCatalog.Notes), manager, Later()));
        }

        if (target == WorkOrderStatus.Cancelled)
        {
            Cancel();
            return order;
        }

        var part = Pick(appliance.Parts);
        if (target == WorkOrderStatus.WaitingForParts || _random.Next(100) < 30)
        {
            Must(order.ChangeStatus(
                StatusAction.WaitForParts, $"Ordered: {part.Description}.", technician, Later()));
            if (target == WorkOrderStatus.WaitingForParts)
            {
                return order;
            }

            Must(order.ChangeStatus(StatusAction.Resume, null, technician, Later()));
            Must(order.AddLine(LineKind.Part, part.Description, _random.Next(1, 3), part.Price, technician));
        }

        if (target != WorkOrderStatus.InProgress || _random.Next(100) < 50)
        {
            var hours = Pick([0.5m, 0.75m, 1m, 1.25m, 1.5m, 2m, 2.5m]);
            Must(order.AddLine(LineKind.Labour, Pick(appliance.Work), hours, SampleCatalog.HourlyRate, technician));
        }

        if (target == WorkOrderStatus.InProgress)
        {
            return order;
        }

        Must(order.ChangeStatus(StatusAction.Complete, null, technician, Later()));
        if (target == WorkOrderStatus.Closed)
        {
            Must(order.ChangeStatus(StatusAction.Close, null, manager, Later()));
        }

        return order;
    }

    /// <summary>Old orders are finished. The open ones are among the recent orders, like in a real shop.</summary>
    private WorkOrderStatus PickStatus(double ageInDays)
    {
        var roll = _random.Next(100);
        return ageInDays switch
        {
            > 75 => roll < 88 ? WorkOrderStatus.Closed : WorkOrderStatus.Cancelled,
            > 21 => roll switch
            {
                < 40 => WorkOrderStatus.Closed,
                < 62 => WorkOrderStatus.Completed,
                < 68 => WorkOrderStatus.Cancelled,
                < 80 => WorkOrderStatus.InProgress,
                < 88 => WorkOrderStatus.WaitingForParts,
                < 94 => WorkOrderStatus.Assigned,
                _ => WorkOrderStatus.New,
            },
            _ => roll switch
            {
                < 30 => WorkOrderStatus.New,
                < 55 => WorkOrderStatus.Assigned,
                < 78 => WorkOrderStatus.InProgress,
                < 88 => WorkOrderStatus.WaitingForParts,
                < 96 => WorkOrderStatus.Completed,
                _ => WorkOrderStatus.Cancelled,
            },
        };
    }

    private T Pick<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];

    private static void Must(Result result)
    {
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"The sample data broke a rule: {result.Error.Code}.");
        }
    }

    private static T Must<T>(Result<T> result)
    {
        Must((Result)result);
        return result.Value;
    }
}
