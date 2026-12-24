using FluentValidation;

namespace Conference.Application.Display.SetDisplaySwitch;

/// <summary>The switch position must be given.</summary>
public sealed class SetDisplaySwitchCommandValidator : AbstractValidator<SetDisplaySwitchCommand>
{
    /// <summary>Creates the rule.</summary>
    public SetDisplaySwitchCommandValidator()
    {
        RuleFor(command => command.IsLive).NotNull().WithMessage("isLive is required: true or false.");
    }
}
