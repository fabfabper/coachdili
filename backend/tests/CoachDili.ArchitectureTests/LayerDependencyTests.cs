using System.Reflection;
using NetArchTest.Rules;
using Shouldly;

namespace CoachDili.ArchitectureTests;

public sealed class LayerDependencyTests
{
    private const string _domain = "CoachDili.Domain";
    private const string _application = "CoachDili.Application";
    private const string _infrastructure = "CoachDili.Infrastructure";
    private const string _api = "CoachDili.Api";

    [Fact]
    public void Domain_DependsOnNoOtherLayer() =>
        AssertNoDependencies(_domain, _application, _infrastructure, _api);

    [Fact]
    public void Domain_DependsOnNoFrameworks() =>
        AssertNoDependencies(_domain, "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql");

    [Fact]
    public void Application_DependsOnlyOnDomain() =>
        AssertNoDependencies(_application, _infrastructure, _api);

    [Fact]
    public void Application_DependsOnNoWebOrDatabaseDriver() =>
        AssertNoDependencies(_application, "Microsoft.AspNetCore", "Npgsql");

    [Fact]
    public void Infrastructure_DoesNotDependOnApi() =>
        AssertNoDependencies(_infrastructure, _api);

    [Fact]
    public void Api_DoesNotUsePersistenceDirectly() =>
        AssertNoDependencies(_api, "CoachDili.Infrastructure.Persistence", "Microsoft.EntityFrameworkCore");

    private static void AssertNoDependencies(string assemblyName, params string[] forbidden)
    {
        var result = Types.InAssembly(Assembly.Load(assemblyName))
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"{assemblyName} must not depend on {string.Join(", ", forbidden)}. Offending types: " +
            string.Join(", ", result.FailingTypes?.Select(t => t.FullName) ?? []));
    }
}
