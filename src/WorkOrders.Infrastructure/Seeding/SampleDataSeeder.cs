using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using WorkOrders.Application;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Identity;
using WorkOrders.Infrastructure.Persistence;
using WorkOrders.Infrastructure.Persistence.Configurations;

namespace WorkOrders.Infrastructure.Seeding;

/// <summary>
/// Fills an empty database with invented data for Development and Demo.
/// The orders are built with the same methods the app uses, so the sample data can't break a rule.
/// </summary>
internal sealed class SampleDataSeeder(
    AppDbContext db,
    UserManager<LoginAccount> accounts,
    TimeProvider time,
    CompanyTime company,
    IHostEnvironment environment,
    IConfiguration configuration)
{
    /// <summary>The password of every sample login. It opens nothing but sample data.</summary>
    public const string DemoPassword = "Demo-1234";

    private const string OrdersSetting = "SampleData:Orders";
    private const int DefaultOrderCount = 300;
    private const int OrdersPerSave = 1000;
    private const int CustomerCount = 40;
    private const int ArchivedCustomers = 3;
    private const int DaysBack = 365;

    // Assign, start, note, wait for parts, resume, complete and close.
    private const int MostSteps = 7;

    // A fixed seed gives the same data on every run. Only the dates move, because they count back from today.
    private readonly Random _random = new(4711);
    private int _openOrders;
    private int _overdueOwed;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        // The sample logins share one known password, so they must never reach a real installation.
        if (!environment.IsDevelopmentOrDemo())
        {
            throw new InvalidOperationException("Sample data is only for the Development and Demo environments.");
        }

        var orderCount = configuration.GetValue(OrdersSetting, DefaultOrderCount);
        if (orderCount < 1)
        {
            throw new InvalidOperationException(
                $"The setting '{OrdersSetting}' is '{orderCount}'. Use a number of 1 or more.");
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

        var hours = new WorkingHours(company, now);
        var today = DateOnly.FromDateTime(company.ClockAt(now));
        var lastCreation = hours.Latest.AddMinutes(-MostSteps);
        var createdDates = Enumerable.Range(0, orderCount)
            .Select(_ => hours.On(today.AddDays(-_random.Next(DaysBack)), _random.Next(WorkingHours.Minutes)))
            .Select(at => Earlier(at, lastCreation))
            .Order()
            .ToList();
        var longTitleAt = orderCount - 20;

        foreach (var indexes in Enumerable.Range(0, orderCount).Chunk(OrdersPerSave))
        {
            foreach (var index in indexes)
            {
                var order = NewOrder(
                    createdDates[index], hours, Pick(customers), managers, technicians, withLongTitle: index == longTitleAt);

                // The numbers follow the creation dates. In one save the database would hand them out
                // in an order of its own, so they are set here.
                db.Entry(order).Property(added => added.Number).CurrentValue = index + 1;
                db.WorkOrders.Add(order);
            }

            await db.SaveChangesAsync(cancellationToken);

            // Without this every save would look through all the orders of the saves before it.
            db.ChangeTracker.Clear();
        }

        // The next order goes on after the last number set above.
        await db.Database.ExecuteSqlAsync(
            $"SELECT setval({WorkOrderConfiguration.NumberSequence}, {orderCount})", cancellationToken);

        // Archived last, because an archived customer can't get a new order.
        db.Customers.AttachRange(customers);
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
        WorkingHours hours,
        Customer customer,
        List<User> managers,
        List<User> technicians,
        bool withLongTitle)
    {
        var appliance = withLongTitle ? SampleCatalog.Appliances[0] : Pick(SampleCatalog.Appliances);
        var title = withLongTitle ? SampleCatalog.LongTitle : Pick(appliance.Problems);
        var manager = Pick(managers);
        var target = PickStatus((hours.Latest - createdAt).TotalDays);

        var order = Must(WorkOrder.Create(
            customer, title, Pick(SampleCatalog.Descriptions), Pick(appliance.Models),
            Pick(Enum.GetValues<Priority>()), DueDate(createdAt, hours.Latest, target), manager, createdAt));

        var cancelAfter = _random.Next(3);
        WorkOn(new Job(order, appliance, manager, target, cancelAfter, new StepClock(createdAt, hours, _random)), technicians);

        return order;
    }

    /// <summary>
    /// An order that is still open is due around today, and every fourth one of them is overdue.
    /// With a due date a few days after the creation, every open order older than two weeks would be late.
    /// A due date is never before the day the order was created.
    /// </summary>
    private DateOnly? DueDate(DateTimeOffset createdAt, DateTimeOffset now, WorkOrderStatus target)
    {
        var created = DateOnly.FromDateTime(company.ClockAt(createdAt));
        var today = DateOnly.FromDateTime(company.ClockAt(now));
        var staysOpen = target is not (WorkOrderStatus.Completed or WorkOrderStatus.Closed or WorkOrderStatus.Cancelled);

        if (staysOpen && ++_openOrders % 4 == 0)
        {
            _overdueOwed++;
        }

        // An order created today can't be overdue. The next open order is overdue in its place.
        if (staysOpen && _overdueOwed > 0 && created < today)
        {
            _overdueOwed--;
            var earliest = created > today.AddDays(-10) ? created : today.AddDays(-10);
            return earliest.AddDays(_random.Next(today.DayNumber - earliest.DayNumber));
        }

        if (_random.Next(100) < 15)
        {
            return null;
        }

        return staysOpen ? today.AddDays(_random.Next(15)) : created.AddDays(_random.Next(2, 15));
    }

    /// <summary>Takes the order step by step to its target status and stops there.</summary>
    private void WorkOn(Job job, List<User> technicians)
    {
        if (job.Target == WorkOrderStatus.New || CancelIfDue(job, afterStep: 0))
        {
            return;
        }

        var technician = Pick(technicians);
        Must(job.Order.Assign(technician, job.Manager, job.Clock.Later()));
        if (job.Target == WorkOrderStatus.Assigned || CancelIfDue(job, afterStep: 1))
        {
            return;
        }

        Start(job, technician);
        if (CancelIfDue(job, afterStep: 2) || !GetParts(job, technician))
        {
            return;
        }

        AddLabour(job, technician);
        if (job.Target != WorkOrderStatus.InProgress)
        {
            AddPartFromStock(job, technician);
            Finish(job, technician);
        }
    }

    /// <summary>A cancelled order is cancelled while New, once assigned or once started.</summary>
    private bool CancelIfDue(Job job, int afterStep)
    {
        if (job.Target != WorkOrderStatus.Cancelled || job.CancelAfter != afterStep)
        {
            return false;
        }

        Must(job.Order.ChangeStatus(
            StatusAction.Cancel, Pick(SampleCatalog.CancelReasons), job.Manager, job.Clock.Later()));
        return true;
    }

    private void Start(Job job, User technician)
    {
        Must(job.Order.ChangeStatus(StatusAction.Start, null, technician, job.Clock.Later()));
        if (_random.Next(100) < 35)
        {
            Must(job.Order.AddNote(Pick(SampleCatalog.Notes), job.Manager, job.Clock.Later()));
        }
    }

    /// <summary>
    /// Some repairs wait for a part and go on when it arrives. Answers false when the order is still waiting.
    /// </summary>
    private bool GetParts(Job job, User technician)
    {
        var part = Pick(job.Appliance.Parts);
        var staysWaiting = job.Target == WorkOrderStatus.WaitingForParts;
        if (!staysWaiting && _random.Next(100) >= 30)
        {
            return true;
        }

        Must(job.Order.ChangeStatus(
            StatusAction.WaitForParts, $"Ordered: {part.Description}.", technician, job.Clock.Later()));
        if (staysWaiting)
        {
            return false;
        }

        Must(job.Order.ChangeStatus(StatusAction.Resume, null, technician, job.Clock.Later()));
        Must(job.Order.AddLine(LineKind.Part, part.Description, _random.Next(1, 3), part.Price, technician));
        return true;
    }

    /// <summary>A finished order always has its labour line. One that is still in progress has it half of the time.</summary>
    private void AddLabour(Job job, User technician)
    {
        if (job.Target == WorkOrderStatus.InProgress && _random.Next(100) >= 50)
        {
            return;
        }

        var hours = Pick([0.5m, 0.75m, 1m, 1.25m, 1.5m, 2m, 2.5m]);
        Must(job.Order.AddLine(
            LineKind.Labour, Pick(job.Appliance.Work), hours, SampleCatalog.HourlyRate, technician));
    }

    /// <summary>
    /// Not every part has to be ordered. Together with the orders that waited for one,
    /// about half of the finished orders have a part line.
    /// </summary>
    private void AddPartFromStock(Job job, User technician)
    {
        if (job.Order.Lines.Any(line => line.Kind == LineKind.Part) || _random.Next(100) >= 30)
        {
            return;
        }

        var part = Pick(job.Appliance.Parts);
        Must(job.Order.AddLine(LineKind.Part, part.Description, _random.Next(1, 3), part.Price, technician));
    }

    private static void Finish(Job job, User technician)
    {
        Must(job.Order.ChangeStatus(StatusAction.Complete, null, technician, job.Clock.Later()));
        if (job.Target == WorkOrderStatus.Closed)
        {
            Must(job.Order.ChangeStatus(StatusAction.Close, null, job.Manager, job.Clock.Later()));
        }
    }

    /// <summary>
    /// Old orders are finished. The open ones are among the recent orders, like in a real shop.
    /// Almost half of the newest orders are finished too, so every week of the dashboard's chart has completed orders.
    /// </summary>
    private WorkOrderStatus PickStatus(double ageInDays)
    {
        var roll = _random.Next(100);
        return ageInDays switch
        {
            > 75 => roll < 88 ? WorkOrderStatus.Closed : WorkOrderStatus.Cancelled,
            > 21 => roll switch
            {
                < 5 => WorkOrderStatus.New,
                < 13 => WorkOrderStatus.Assigned,
                < 25 => WorkOrderStatus.InProgress,
                < 35 => WorkOrderStatus.WaitingForParts,
                < 55 => WorkOrderStatus.Completed,
                < 96 => WorkOrderStatus.Closed,
                _ => WorkOrderStatus.Cancelled,
            },
            _ => roll switch
            {
                < 22 => WorkOrderStatus.New,
                < 34 => WorkOrderStatus.Assigned,
                < 48 => WorkOrderStatus.InProgress,
                < 54 => WorkOrderStatus.WaitingForParts,
                < 84 => WorkOrderStatus.Completed,
                < 96 => WorkOrderStatus.Closed,
                _ => WorkOrderStatus.Cancelled,
            },
        };
    }

    private T Pick<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];

    private static DateTimeOffset Earlier(DateTimeOffset one, DateTimeOffset other) => one < other ? one : other;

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

    /// <summary>One sample order with what its steps need: who created it and how far it gets.</summary>
    private sealed record Job(
        WorkOrder Order,
        SampleAppliance Appliance,
        User Manager,
        WorkOrderStatus Target,
        int CancelAfter,
        StepClock Clock);

    /// <summary>
    /// Each step of an order happens a while after the one before, in the working hours.
    /// The last minutes are kept for the steps that may still come, one minute each,
    /// so two steps never happen at the same moment.
    /// </summary>
    private sealed class StepClock(DateTimeOffset createdAt, WorkingHours hours, Random random)
    {
        private readonly int _longestStep =
            Math.Clamp((int)((hours.Latest - createdAt).TotalMinutes / 8), 31, 36 * 60);
        private DateTimeOffset _at = createdAt;
        private int _stepsLeft = MostSteps;

        public DateTimeOffset Later()
        {
            var next = hours.Within(_at.AddMinutes(random.Next(30, _longestStep)), random.Next(WorkingHours.Minutes));
            return _at = Earlier(next, hours.Latest.AddMinutes(-(--_stepsLeft)));
        }
    }
}
