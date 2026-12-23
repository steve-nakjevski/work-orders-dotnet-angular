using System.Reflection;
using System.Xml.Linq;

namespace WorkOrders.Api.Tests;

public sealed class ArchitectureTests
{
    [Theory]
    [InlineData("WorkOrders.Domain")]
    [InlineData("WorkOrders.Application", "WorkOrders.Domain")]
    [InlineData("WorkOrders.Infrastructure", "WorkOrders.Application", "WorkOrders.Domain")]
    [InlineData("WorkOrders.Api", "WorkOrders.Application", "WorkOrders.Infrastructure")]
    public void Project_references_only_the_projects_it_is_allowed_to(string project, params string[] allowed)
    {
        var projectFile = XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", project, $"{project}.csproj"));

        // Project files use backslashes, which Path does not split on Linux.
        var referenced = projectFile.Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => element.Attribute("Include")!.Value.Replace('\\', '/'))
            .Select(Path.GetFileNameWithoutExtension)
            .Order();

        Assert.Equal(allowed.Order(), referenced);
    }

    [Theory]
    [InlineData("Npgsql")]
    [InlineData("Microsoft.AspNetCore")]
    [InlineData("Microsoft.Extensions.Identity")]
    [InlineData("ClosedXML")]
    public void Application_uses_nothing_from(string outerLibrary)
    {
        Assert.DoesNotContain(ReferencesOf("WorkOrders.Application"), name => BelongsTo(name, outerLibrary));
    }

    // The Api project gets these libraries through Infrastructure. The compiler lists
    // a library in the built assembly only when the code uses it, so this fails as soon
    // as an endpoint goes around the handlers.
    [Theory]
    [InlineData("Npgsql")]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("ClosedXML")]
    public void Api_uses_nothing_from(string dataLibrary)
    {
        Assert.DoesNotContain(ReferencesOf("WorkOrders.Api"), name => BelongsTo(name, dataLibrary));
    }

    private static IEnumerable<string> ReferencesOf(string assembly) =>
        Assembly.Load(assembly).GetReferencedAssemblies().Select(reference => reference.Name!);

    private static bool BelongsTo(string assembly, string library) =>
        assembly == library || assembly.StartsWith(library + ".", StringComparison.Ordinal);

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WorkOrders.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("WorkOrders.slnx was not found above the test folder.");
    }
}
