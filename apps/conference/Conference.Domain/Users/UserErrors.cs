using Conference.Domain.Common;

namespace Conference.Domain.Users;

/// <summary>Expected failures when creating or changing a <see cref="User"/>.</summary>
public static class UserErrors
{
    /// <summary>First name is blank.</summary>
    public static readonly Error FirstNameRequired = new("User.FirstNameRequired", "First name is required.");

    /// <summary>First name is too long.</summary>
    public static readonly Error FirstNameTooLong = new("User.FirstNameTooLong", $"First name must be at most {User.MaxNameLength} characters.");

    /// <summary>Last name is blank.</summary>
    public static readonly Error LastNameRequired = new("User.LastNameRequired", "Last name is required.");

    /// <summary>Last name is too long.</summary>
    public static readonly Error LastNameTooLong = new("User.LastNameTooLong", $"Last name must be at most {User.MaxNameLength} characters.");

    /// <summary>Email is blank.</summary>
    public static readonly Error EmailRequired = new("User.EmailRequired", "Email is required.");

    /// <summary>Email has no @.</summary>
    public static readonly Error EmailInvalid = new("User.EmailInvalid", "Email must be a valid email address.");

    /// <summary>Email is too long.</summary>
    public static readonly Error EmailTooLong = new("User.EmailTooLong", $"Email must be at most {User.MaxEmailLength} characters.");

    /// <summary>Username is blank.</summary>
    public static readonly Error UsernameRequired = new("User.UsernameRequired", "Username is required.");

    /// <summary>Username is too long.</summary>
    public static readonly Error UsernameTooLong = new("User.UsernameTooLong", $"Username must be at most {User.MaxNameLength} characters.");

    /// <summary>No password hash was supplied.</summary>
    public static readonly Error PasswordHashRequired = new("User.PasswordHashRequired", "A password hash is required.");
}
