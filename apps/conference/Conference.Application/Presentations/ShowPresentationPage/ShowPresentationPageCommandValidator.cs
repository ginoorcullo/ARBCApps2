using FluentValidation;

namespace Conference.Application.Presentations.ShowPresentationPage;

/// <summary>Checks both fields are there; whether the page exists is the Domain's rule.</summary>
public sealed class ShowPresentationPageCommandValidator : AbstractValidator<ShowPresentationPageCommand>
{
    /// <summary>Creates the rules.</summary>
    public ShowPresentationPageCommandValidator()
    {
        RuleFor(command => command.PresentationId)
            .NotNull()
            .WithMessage("The presentation is required.");

        RuleFor(command => command.PageNumber)
            .NotNull()
            .WithMessage("The page number is required.")
            .GreaterThanOrEqualTo(1)
            .WithMessage("The page number must be at least 1.");
    }
}
