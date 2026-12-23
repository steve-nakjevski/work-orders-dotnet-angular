using System.Reflection;
using System.Xml.Linq;

namespace WorkOrders.Domain.Tests;

public sealed class DomainReferencesTests
{
    [Fact]
    public void Domain_assembly_references_only_the_base_library()
    {
        var domain = Assembly.Load("WorkOrders.Domain");

        var references = domain.GetReferencedAssemblies().Select(reference => reference.Name);

        Assert.All(references, name => Assert.StartsWith("System.", name));
    }

    [Fact]
    public void Domain_project_has_no_project_or_package_references()
    {
        var project = XDocument.Load(Path.Combine(
            FindRepositoryRoot(), "src", "WorkOrders.Domain", "WorkOrders.Domain.csproj"));

        var references = project.Descendants()
            .Where(element => element.Name.LocalName is "ProjectReference" or "PackageReference");

        Assert.Empty(references);
    }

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
