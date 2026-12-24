using Conference.Domain.References;
using Conference.Domain.Users;

namespace Conference.UnitTests.Domain.Users;

/// <summary>FR-011: 5 failures in a row lock the account for 15 minutes; a success resets the count.</summary>
public class UserLockoutTests
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(15);
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private static User NewUser() => User.Create("Ana", "Reyes", "ana@example.com", "ana", AccessId.Host, "hash").Value;

    private static void Fail(User user, int times)
    {
        for (int i = 0; i < times; i++)
        {
            user.RecordFailedSignIn(Now, MaxAttempts, Lockout);
        }
    }

    [Test]
    public void NewUser_HasNoFailuresAndIsNotLocked()
    {
        User user = NewUser();

        Assert.Multiple(() =>
        {
            Assert.That(user.FailedSignInCount, Is.Zero);
            Assert.That(user.LockoutEndsAt, Is.Null);
            Assert.That(user.IsLockedOut(Now), Is.False);
        });
    }

    [Test]
    public void FourFailures_CountFourAndNotLocked()
    {
        User user = NewUser();

        Fail(user, 4);

        Assert.Multiple(() =>
        {
            Assert.That(user.FailedSignInCount, Is.EqualTo(4));
            Assert.That(user.IsLockedOut(Now), Is.False);
        });
    }

    [Test]
    public void FifthFailure_LocksFor15MinutesAndResetsCount()
    {
        User user = NewUser();

        bool lockedNow = false;
        for (int i = 0; i < MaxAttempts; i++)
        {
            lockedNow = user.RecordFailedSignIn(Now, MaxAttempts, Lockout);
        }

        Assert.Multiple(() =>
        {
            Assert.That(lockedNow, Is.True);
            Assert.That(user.LockoutEndsAt, Is.EqualTo(Now + Lockout));
            Assert.That(user.FailedSignInCount, Is.Zero);
        });
    }

    [Test]
    public void IsLockedOut_TrueBeforeEndFalseAtAndAfter()
    {
        User user = NewUser();
        Fail(user, MaxAttempts);

        Assert.Multiple(() =>
        {
            Assert.That(user.IsLockedOut(Now + Lockout - TimeSpan.FromSeconds(1)), Is.True);
            Assert.That(user.IsLockedOut(Now + Lockout), Is.False);
            Assert.That(user.IsLockedOut(Now + Lockout + TimeSpan.FromMinutes(1)), Is.False);
        });
    }

    [Test]
    public void RecordSuccessfulSignIn_ClearsCountAndLockout()
    {
        User user = NewUser();
        Fail(user, MaxAttempts + 2);

        user.RecordSuccessfulSignIn();

        Assert.Multiple(() =>
        {
            Assert.That(user.FailedSignInCount, Is.Zero);
            Assert.That(user.LockoutEndsAt, Is.Null);
        });
    }

    [Test]
    public void ClearLockout_ClearsCountAndLockout()
    {
        User user = NewUser();
        Fail(user, MaxAttempts);

        user.ClearLockout();

        Assert.Multiple(() =>
        {
            Assert.That(user.FailedSignInCount, Is.Zero);
            Assert.That(user.LockoutEndsAt, Is.Null);
            Assert.That(user.IsLockedOut(Now), Is.False);
        });
    }
}
