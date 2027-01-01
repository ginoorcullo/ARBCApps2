using Identity.Domain.Accounts;
using Shared.Domain;

namespace Identity.UnitTests.Domain.Accounts;

/// <summary>The states of a password reset code: usable, used, cancelled, expired.</summary>
public class PasswordResetCodeTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ExpiresAt = Now.AddMinutes(30);

    private static PasswordResetCode NewCode() =>
        PasswordResetCode.Issue(Guid.CreateVersion7(), "code-hash", ExpiresAt, requestedByAdmin: false);

    [TestCase(true)]
    [TestCase(false)]
    public void Issue_SetsEveryField(bool requestedByAdmin)
    {
        Guid userId = Guid.CreateVersion7();

        PasswordResetCode code = PasswordResetCode.Issue(userId, "code-hash", ExpiresAt, requestedByAdmin);

        Assert.Multiple(() =>
        {
            Assert.That(code.Id.Version, Is.EqualTo(7));
            Assert.That(code.UserId, Is.EqualTo(userId));
            Assert.That(code.CodeHash, Is.EqualTo("code-hash"));
            Assert.That(code.ExpiresAt, Is.EqualTo(ExpiresAt));
            Assert.That(code.RequestedByAdmin, Is.EqualTo(requestedByAdmin));
            Assert.That(code.UsedAt, Is.Null);
            Assert.That(code.CancelledAt, Is.Null);
            Assert.That(code.IsUsable(Now), Is.True);
        });
    }

    [Test]
    public void IsUsable_FalseAtAndAfterExpiry()
    {
        PasswordResetCode code = NewCode();

        Assert.Multiple(() =>
        {
            Assert.That(code.IsUsable(ExpiresAt.AddSeconds(-1)), Is.True);
            Assert.That(code.IsUsable(ExpiresAt), Is.False);
            Assert.That(code.IsUsable(ExpiresAt.AddDays(1)), Is.False);
        });
    }

    [Test]
    public void Use_SetsUsedAt_AndASecondUseFails()
    {
        PasswordResetCode code = NewCode();

        Result first = code.Use(Now);
        Result second = code.Use(Now.AddMinutes(1));

        Assert.Multiple(() =>
        {
            Assert.That(first.IsSuccess, Is.True);
            Assert.That(code.UsedAt, Is.EqualTo(Now));
            Assert.That(code.IsUsable(Now), Is.False);
            Assert.That(second.Error, Is.EqualTo(AuthErrors.InvalidResetCode));
        });
    }

    [Test]
    public void Use_OnCancelledCode_Fails()
    {
        PasswordResetCode code = NewCode();
        code.Cancel(Now);

        Result result = code.Use(Now);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidResetCode));
            Assert.That(code.CancelledAt, Is.EqualTo(Now));
            Assert.That(code.UsedAt, Is.Null);
        });
    }

    [Test]
    public void Use_OnExpiredCode_Fails()
    {
        Result result = NewCode().Use(ExpiresAt);

        Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidResetCode));
    }

    [Test]
    public void Cancel_DoesNothingOnAUsedCode()
    {
        PasswordResetCode code = NewCode();
        code.Use(Now);

        code.Cancel(Now.AddMinutes(1));

        Assert.That(code.CancelledAt, Is.Null);
    }

    [Test]
    public void Cancel_Twice_KeepsTheFirstTime()
    {
        PasswordResetCode code = NewCode();

        code.Cancel(Now);
        code.Cancel(Now.AddMinutes(1));

        Assert.That(code.CancelledAt, Is.EqualTo(Now));
    }
}
