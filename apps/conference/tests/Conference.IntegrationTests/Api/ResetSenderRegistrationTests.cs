using Conference.Application.Abstractions;
using Conference.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;

namespace Conference.IntegrationTests.Api;

/// <summary>Reset codes reach the log in Development only; a hosted environment drops them (FR-023, research R7).</summary>
public class ResetSenderRegistrationTests
{
    [TestCase("Development", typeof(LoggingPasswordResetSender))]
    [TestCase("Production", typeof(NullPasswordResetSender))]
    [TestCase("Staging", typeof(NullPasswordResetSender))]
    public void EachEnvironment_GetsTheRightSender(string environment, Type expected)
    {
        using ApiFactory factory = new(environment);

        IPasswordResetSender sender = factory.Services.GetRequiredService<IPasswordResetSender>();

        Assert.That(sender, Is.TypeOf(expected));
    }
}
