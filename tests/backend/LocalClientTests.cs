using Factory.Local;
using Xunit;

namespace Factory.Tests;

public sealed class LocalClientTests
{
    [Theory]
    [InlineData("win", "Factory.Local.exe")]
    [InlineData("osx", "Factory.Local")]
    [InlineData("linux", "Factory.Local")]
    public void ExecutableNamesMatchPlatform(string platform, string expected) =>
        Assert.Equal(expected, LocalPaths.ExecutableName(platform));

    [Fact]
    public void ConfigurationPreservesExistingSecrets()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        try
        {
            var template = Path.Combine(dir, "template");
            var target = Path.Combine(dir, ".env");
            File.WriteAllText(template, "FACTORY_ADMIN_TOKEN=\nFACTORY_RUNNER_TOKEN=\nFACTORY_DB_PASSWORD=\nAPI_PORT=8080\n");
            LocalEnvironment.Initialize(template, target);
            var first = File.ReadAllText(target);
            LocalEnvironment.Initialize(template, target);
            Assert.Equal(first, File.ReadAllText(target));
            Assert.DoesNotContain("FACTORY_ADMIN_TOKEN=\n", first);
            Assert.Contains("API_PORT=8080", first);
            Assert.NotEqual(LocalEnvironment.Read(target, "FACTORY_ADMIN_TOKEN"), LocalEnvironment.Read(target, "FACTORY_RUNNER_TOKEN"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void RejectsBundleInsideInstallation()
    {
        Assert.True(LocalPaths.IsWithin("/tmp/factory/releases/v1", "/tmp/factory"));
        Assert.False(LocalPaths.IsWithin("/tmp/factory-other", "/tmp/factory"));
    }
}
