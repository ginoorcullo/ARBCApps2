using Conference.Application.Abstractions;
using Conference.Domain.Presentations;
using FluentValidation;

namespace Conference.Application.Presentations.StartPresentationUpload;

/// <summary>Checks the file name and the page count before anything is kept (feature 016, FR-007b).</summary>
public sealed class StartPresentationUploadCommandValidator : AbstractValidator<StartPresentationUploadCommand>
{
    /// <summary>The longest file name kept, after trimming.</summary>
    public const int MaxFileNameLength = 200;

    /// <summary>Creates the rules.</summary>
    /// <param name="options">The page limit.</param>
    public StartPresentationUploadCommandValidator(PresentationOptions options)
    {
        RuleFor(command => command.FileName)
            .Must(fileName => !string.IsNullOrWhiteSpace(fileName))
            .WithMessage("Choose a file.")
            // DependentRules only runs once the rule above passed, so the name isn't null here.
            .DependentRules(() => RuleFor(command => command.FileName)
                .Must(fileName => fileName!.Trim().Length <= MaxFileNameLength)
                .WithMessage($"The file name must be at most {MaxFileNameLength} characters."));

        // The dotted code lets ValidationBehavior keep the specific code when it's the only problem.
        RuleFor(command => command.PageCount)
            .NotNull()
            .WithMessage("The page count is required.")
            .Must(pageCount => pageCount is null || (pageCount >= 1 && pageCount <= options.MaxPages))
            .WithErrorCode(PresentationErrors.TooManyPages.Code)
            .WithMessage(PresentationErrors.TooManyPages.Message);
    }
}
