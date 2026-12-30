using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Shared.UnitTests.Api;

/// <summary>A hosting environment with a chosen name, such as Development or Production.</summary>
/// <param name="environmentName">The name.</param>
internal sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = environmentName;

    public string ApplicationName { get; set; } = "Shared.UnitTests";

    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
