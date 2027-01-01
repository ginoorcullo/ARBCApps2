using Identity.Application.Abstractions;
using Identity.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.IntegrationTests.Api;

/// <summary>Reset codes reach the log in Development only; a hosted environment can't deliver them.</summary>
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
