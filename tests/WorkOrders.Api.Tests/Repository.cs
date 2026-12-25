namespace WorkOrders.Api.Tests;

internal static class Repository
{
    /// <summary>The folder with the solution file, above the folder the tests run in.</summary>
    public static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WorkOrders.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("WorkOrders.slnx was not found.");
    }
}
