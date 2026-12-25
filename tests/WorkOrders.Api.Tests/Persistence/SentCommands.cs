using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.Persistence;

/// <summary>Keeps the text of every query that EF sends, for tests that read the SQL or count the queries.</summary>
internal sealed class SentCommands : DbCommandInterceptor
{
    public ConcurrentQueue<string> Texts { get; } = [];

    /// <summary>
    /// Another API on the shared database that reports its queries here.
    /// The queries of other tests go through the API of the fixture, so they are not in the list.
    /// </summary>
    public WebApplicationFactory<Program> CreateApi(ApiFixture fixture) =>
        fixture
            .CreateFactory(
                fixture.ConnectionString,
                settings: [("Login:AttemptsPerMinute", "100000"), ("SampleData:Enabled", "false")])
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(this))));

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Texts.Enqueue(command.CommandText);
        return ValueTask.FromResult(result);
    }
}
