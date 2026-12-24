using Conference.Domain.Common;
using Conference.Domain.References;
using Conference.Domain.Users;

namespace Conference.UnitTests.Domain.Users;

public class UserTests
{
    private const string Hash = "AQAAAAIAAYagAAAAEExampleHashValue==";

    private static Result<User> Create(
        string firstName = "Ana",
        string lastName = "Reyes",
        string email = "ana@example.com",
        string username = "ana",
        string passwordHash = Hash) =>
        User.Create(firstName, lastName, email, username, AccessId.Host, passwordHash);

    [Test]
    public void Create_WithValidInput_TrimsAndBuildsDetails()
    {
        Result<User> result = Create(firstName: "  Ana ", lastName: " Reyes ", email: " ana@example.com ", username: " ana ");

        Assert.That(result.IsSuccess, Is.True);
        User user = result.Value;
        Assert.Multiple(() =>
        {
            Assert.That(user.FirstName, Is.EqualTo("Ana"));
            Assert.That(user.LastName, Is.EqualTo("Reyes"));
            Assert.That(user.Email, Is.EqualTo("ana@example.com"));
            Assert.That(user.Username, Is.EqualTo("ana"));
            Assert.That(user.AccessId, Is.EqualTo(AccessId.Host));
            Assert.That(user.Id.Version, Is.EqualTo(7));
            Assert.That(user.Details.UserId, Is.EqualTo(user.Id));
            Assert.That(user.Details.Password, Is.EqualTo(Hash));
        });
    }

    [TestCase("", "User.FirstNameRequired")]
    [TestCase("   ", "User.FirstNameRequired")]
    public void Create_BlankFirstName_Fails(string value, string code) =>
        AssertFails(Create(firstName: value), code);

    [Test]
    public void Create_LongFirstName_Fails() => AssertFails(Create(firstName: new string('a', 51)), "User.FirstNameTooLong");

    [Test]
    public void Create_BlankLastName_Fails() => AssertFails(Create(lastName: " "), "User.LastNameRequired");

    [Test]
    public void Create_LongLastName_Fails() => AssertFails(Create(lastName: new string('a', 51)), "User.LastNameTooLong");

    [Test]
    public void Create_BlankUsername_Fails() => AssertFails(Create(username: ""), "User.UsernameRequired");

    [Test]
    public void Create_LongUsername_Fails() => AssertFails(Create(username: new string('a', 51)), "User.UsernameTooLong");

    [Test]
    public void Create_BlankEmail_Fails() => AssertFails(Create(email: " "), "User.EmailRequired");

    [Test]
    public void Create_EmailWithoutAt_Fails() => AssertFails(Create(email: "ana.example.com"), "User.EmailInvalid");

    [Test]
    public void Create_EmailOf255_Fails() => AssertFails(Create(email: EmailOfLength(255)), "User.EmailTooLong");

    [Test]
    public void Create_EmailOf254_IsAccepted() => Assert.That(Create(email: EmailOfLength(254)).IsSuccess, Is.True);

    [Test]
    public void Create_BlankPasswordHash_Fails() => AssertFails(Create(passwordHash: ""), "User.PasswordHashRequired");

    [Test]
    public void ChangePasswordHash_Blank_Fails()
    {
        User user = Create().Value;

        AssertFails(user.ChangePasswordHash(" "), "User.PasswordHashRequired");
    }

    [Test]
    public void ChangePasswordHash_Valid_ReplacesHash()
    {
        User user = Create().Value;

        Result result = user.ChangePasswordHash("new-hash");

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(user.Details.Password, Is.EqualTo("new-hash"));
        });
    }

    private static string EmailOfLength(int length) => new string('a', length - "@example.com".Length) + "@example.com";

    private static void AssertFails(Result result, string code)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.Code, Is.EqualTo(code));
        });
    }
}
