using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using WorkOrders.Application;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Identity;
using WorkOrders.Infrastructure.Persistence;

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
    IHostEnvironment environment)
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

        var hours = new WorkingHours(company, now);
        var today = DateOnly.FromDateTime(company.ClockAt(now));
        var createdDates = Enumerable.Range(0, OrderCount)
            .Select(_ => hours.On(today.AddDays(-_random.Next(DaysBack)), _random.Next(WorkingHours.Minutes)))
            .Order()
            .ToList();
        var longTitleAt = OrderCount - 20;

        for (var index = 0; index < OrderCount; index++)
        {
            var order = NewOrder(
                createdDates[index], hours, Pick(customers), managers, technicians, withLongTitle: index == longTitleAt);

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
        WorkingHours hours,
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

        var target = PickStatus((hours.Latest - createdAt).TotalDays);
        var cancelAfter = _random.Next(3);
        WorkOn(new Job(order, appliance, manager, target, cancelAfter, new StepClock(createdAt, hours, _random)), technicians);

        return order;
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

    private static void Finish(Job job, User technician)
    {
        Must(job.Order.ChangeStatus(StatusAction.Complete, null, technician, job.Clock.Later()));
        if (job.Target == WorkOrderStatus.Closed)
        {
            Must(job.Order.ChangeStatus(StatusAction.Close, null, job.Manager, job.Clock.Later()));
        }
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

    /// <summary>One sample order with what its steps need: who created it and how far it gets.</summary>
    private sealed record Job(
        WorkOrder Order,
        SampleAppliance Appliance,
        User Manager,
        WorkOrderStatus Target,
        int CancelAfter,
        StepClock Clock);

    /// <summary>Each step of an order happens a while after the one before, in the working hours.</summary>
    private sealed class StepClock(DateTimeOffset createdAt, WorkingHours hours, Random random)
    {
        private readonly int _longestStep =
            Math.Clamp((int)((hours.Latest - createdAt).TotalMinutes / 8), 31, 36 * 60);
        private DateTimeOffset _at = createdAt;

        public DateTimeOffset Later() =>
            _at = hours.Within(_at.AddMinutes(random.Next(30, _longestStep)), random.Next(WorkingHours.Minutes));
    }

    /// <summary>
    /// The sample shop works from 8 to 18 at the company.
    /// Nothing in the sample data happens outside these hours or in the future.
    /// </summary>
    private sealed class WorkingHours(CompanyTime company, DateTimeOffset now)
    {
        public const int Minutes = 10 * 60;

        private static readonly TimeOnly Opens = new(8, 0);
        private static readonly TimeOnly Closes = new(18, 0);

        /// <summary>The last moment at which something can have happened: now, or the last closing time.</summary>
        public DateTimeOffset Latest { get; } = LatestAt(company, now);

        public DateTimeOffset On(DateOnly day, int minutesAfterOpening)
        {
            var at = company.At(day, Opens.AddMinutes(minutesAfterOpening));
            return at > Latest ? Latest : at;
        }

        /// <summary>A moment in the evening or at night moves to the next working day.</summary>
        public DateTimeOffset Within(DateTimeOffset at, int minutesAfterOpening)
        {
            var clock = company.ClockAt(at);
            var day = DateOnly.FromDateTime(clock);
            var timeOfDay = TimeOnly.FromDateTime(clock);
            if (timeOfDay < Opens)
            {
                return On(day, minutesAfterOpening);
            }

            if (timeOfDay > Closes)
            {
                return On(day.AddDays(1), minutesAfterOpening);
            }

            return at > Latest ? Latest : at;
        }

        private static DateTimeOffset LatestAt(CompanyTime company, DateTimeOffset now)
        {
            var clock = company.ClockAt(now);
            var day = DateOnly.FromDateTime(clock);
            var timeOfDay = TimeOnly.FromDateTime(clock);
            if (timeOfDay < Opens)
            {
                return company.At(day.AddDays(-1), Closes);
            }

            return timeOfDay > Closes ? company.At(day, Closes) : now;
        }
    }
}
