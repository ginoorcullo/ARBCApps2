using FluentValidation;

namespace Identity.Application.Accounts.GiveRole;

/// <summary>Shape checks for <see cref="GiveRoleCommand"/>. Whether the role exists is checked by the handler.</summary>
public sealed class GiveRoleCommandValidator : AbstractValidator<GiveRoleCommand>
{
    /// <summary>Creates the rules.</summary>
    public GiveRoleCommandValidator()
    {
        RuleFor(command => command.Role).NotEmpty().WithMessage("Role is required.");
    }
}
