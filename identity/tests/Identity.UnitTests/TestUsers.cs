using Identity.Domain.Accounts;

namespace Identity.UnitTests;

/// <summary>Short ways to put a user in the state a test needs.</summary>
internal static class TestUsers
{
    /// <summary>Turns the account off and returns it, so it fits in one line with creating the user.</summary>
    /// <param name="user">The user.</param>
    /// <returns>The same user.</returns>
    public static User TurnedOff(this User user)
    {
        user.TurnOff();
        return user;
    }
}
