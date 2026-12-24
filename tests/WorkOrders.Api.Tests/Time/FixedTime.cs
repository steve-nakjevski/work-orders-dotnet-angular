namespace WorkOrders.Api.Tests.Time;

/// <summary>A clock that stands still, for tests that depend on the time of day.</summary>
internal sealed class FixedTime(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
