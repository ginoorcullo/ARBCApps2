using Identity.Application.Accounts.CreateResetCode;

namespace Identity.Api.Contracts.Accounts;

/// <summary>A new password reset code, to hand over to the person.</summary>
/// <param name="Code">The code. It is shown only now and can't be looked up later.</param>
/// <param name="ExpiresAt">When it stops working.</param>
public sealed record ResetCodeResponse(string Code, DateTimeOffset ExpiresAt)
{
    /// <summary>Maps the handler's result.</summary>
    /// <param name="resetCode">The new code.</param>
    /// <returns>The response body.</returns>
    public static ResetCodeResponse From(ResetCodeDto resetCode) => new(resetCode.Code, resetCode.ExpiresAt);
}
