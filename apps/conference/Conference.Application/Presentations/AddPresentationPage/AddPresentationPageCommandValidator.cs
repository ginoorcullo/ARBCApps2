using FluentValidation;

namespace Conference.Application.Presentations.AddPresentationPage;

/// <summary>Checks the page number and that there is a picture; the picture itself is checked by the Domain.</summary>
public sealed class AddPresentationPageCommandValidator : AbstractValidator<AddPresentationPageCommand>
{
    /// <summary>Creates the rules.</summary>
    public AddPresentationPageCommandValidator()
    {
        RuleFor(command => command.PageNumber)
            .NotNull()
            .WithMessage("The page number is required.")
            .GreaterThanOrEqualTo(1)
            .WithMessage("The page number must be at least 1.");

        RuleFor(command => command.Content)
            .Must(content => content is { Length: > 0 })
            .WithMessage("The page is empty.");
    }
}
