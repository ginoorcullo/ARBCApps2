using Conference.Api.Hosting;
using Microsoft.Extensions.Configuration;

namespace Conference.IntegrationTests.Api.Hosting;

/// <summary>
/// The API listens on the port Render gives it in <c>PORT</c>, and refuses to start with a value that isn't a port
/// (feature 010 research R4, contracts/container-image.md).
/// </summary>
public class ListenPortTests
{
    [Test]
    public void Unset_ReturnsNull()
    {
        Assert.That(ListenPort.GetUrl(Configuration(port: null)), Is.Null);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Blank_ReturnsNull(string port)
    {
        Assert.That(ListenPort.GetUrl(Configuration(port)), Is.Null);
    }

    [TestCase("10000", "http://0.0.0.0:10000")]
    [TestCase("1", "http://0.0.0.0:1")]
    [TestCase("65535", "http://0.0.0.0:65535")]
    public void ValidPort_ReturnsListenUrl(string port, string expected)
    {
        Assert.That(ListenPort.GetUrl(Configuration(port)), Is.EqualTo(expected));
    }

    [TestCase("0")]
    [TestCase("65536")]
    [TestCase("abc")]
    [TestCase("80.5")]
    [TestCase("-1")]
    [TestCase("+80")]
    public void InvalidPort_RefusesToStart(string port)
    {
        // Assert.Throws fails the test when nothing is thrown, so the returned exception is never null.
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => ListenPort.GetUrl(Configuration(port)))!;

        Assert.That(exception.Message, Does.Contain("PORT").And.Contain(port));
    }

    private static IConfiguration Configuration(string? port) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["PORT"] = port })
            .Build();
}
