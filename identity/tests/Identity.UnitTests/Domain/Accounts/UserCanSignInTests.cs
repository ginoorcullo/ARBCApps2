using Identity.Domain.Accounts;

namespace Identity.UnitTests.Domain.Accounts;

/// <summary>Signing in needs an account that is turned on and not locked.</summary>
public class UserCanSignInTests
{
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(15);
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private static User NewUser() => User.Create("Ana", "Reyes", "ana@example.com", "ana", "hash").Value;

    [Test]
    public void ANewAccount_CanSignIn() => Assert.That(NewUser().CanSignIn(Now), Is.True);

    [Test]
    public void ALockedAccount_CantUntilTheLockEnds()
    {
        User user = NewUser();
        user.RecordFailedSignIn(Now, maxAttempts: 1, Lockout);

        Assert.Multiple(() =>
        {
            Assert.That(user.CanSignIn(Now), Is.False);
            Assert.That(user.CanSignIn(Now + Lockout), Is.True);
            Assert.That(user.IsActive, Is.True, "a lockout doesn't turn the account off");
        });
    }

    [Test]
    public void ATurnedOffAccount_CantSignIn()
    {
        User user = NewUser().TurnedOff();

        Assert.Multiple(() =>
        {
            Assert.That(user.CanSignIn(Now), Is.False);
            Assert.That(user.IsLockedOut(Now), Is.False);
        });
    }
}
