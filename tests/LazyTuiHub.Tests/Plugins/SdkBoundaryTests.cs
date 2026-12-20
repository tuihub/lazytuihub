using LazyTuiHub.Sdk;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class SdkBoundaryTests
{
    private static readonly string[] ForbiddenHostAssemblies =
    [
        "LazyTuiHub",
        "LazyTuiHub.Client",
        "LazyTuiHub.Configuration",
        "LazyTuiHub.Dao",
        "LazyTuiHub.Framework",
        "LazyTuiHub.Interaction",
        "LazyTuiHub.Plugins",
        "LazyTuiHub.Web",
    ];

    private static readonly string[] ForbiddenHostEngineTypes =
    [
        "SqliteDatabase",
        "SchemaMigrator",
        "PipelineRunner",
        "PipelinePlanner",
        "CapabilityCatalog",
    ];

    [Fact]
    public void SdkAssemblyHasNoReferencesToHostOrInternalAssemblies()
    {
        var sdkAssembly = typeof(IApplicationPlugin).Assembly;
        Assert.Equal("LazyTuiHub.Sdk", sdkAssembly.GetName().Name);

        var referencedNames = sdkAssembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        foreach (var forbidden in ForbiddenHostAssemblies)
            Assert.DoesNotContain(forbidden, referencedNames);

        Assert.DoesNotContain(referencedNames, name =>
            string.Equals(name, "LazyTuiHub", StringComparison.Ordinal)
            || name.StartsWith("LazyTuiHub.", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void SdkAssemblyExposesNoHostInternalEngineTypes()
    {
        var sdkAssembly = typeof(IApplicationPlugin).Assembly;
        var definedTypeNames = sdkAssembly.GetTypes().Select(type => type.Name).ToHashSet(StringComparer.Ordinal);

        foreach (var forbidden in ForbiddenHostEngineTypes)
            Assert.DoesNotContain(forbidden, definedTypeNames);
    }
}
