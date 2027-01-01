using System.Reflection;
using Identity.Domain.Accounts;

namespace Identity.UnitTests;

/// <summary>Puts users in a state that no use case can create yet.</summary>
internal static class TestUsers
{
    /// <summary>
    /// Turns the account off. The domain has no method for it until hub admins can manage accounts, so this sets the
    /// property the way EF Core does when it loads such a row.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <returns>The same user.</returns>
    public static User TurnedOff(this User user)
    {
        PropertyInfo isActive = typeof(User).GetProperty(nameof(User.IsActive))!;
        isActive.SetValue(user, false);
        return user;
    }
}
