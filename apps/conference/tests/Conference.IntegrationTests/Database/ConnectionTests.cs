namespace Conference.IntegrationTests.Database;

public class ConnectionTests : DatabaseTestBase
{
    [Test]
    public async Task CanConnect()
    {
        bool canConnect = await NewContext().Database.CanConnectAsync(CancellationToken.None);

        Assert.That(canConnect, Is.True);
    }
}
