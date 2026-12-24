using Conference.Domain.Questions;
using FluentValidation;

namespace Conference.Application.Questions.SubmitQuestion;

/// <summary>
/// Checks every field, so every problem is reported at once (FR-004). Lengths are measured after trimming, as
/// <see cref="QuestionPool.Create"/> stores them.
/// </summary>
public sealed class SubmitQuestionCommandValidator : AbstractValidator<SubmitQuestionCommand>
{
    /// <summary>Creates the rules.</summary>
    public SubmitQuestionCommandValidator()
    {
        // The dotted error codes let ValidationBehavior keep the specific code when it's the only problem.
        RuleFor(command => command.Question)
            .Must(question => !string.IsNullOrWhiteSpace(question))
            .WithErrorCode(QuestionErrors.TextRequired.Code)
            .WithMessage(QuestionErrors.TextRequired.Message)
            .DependentRules(() => RuleFor(command => command.Question)
                .Must(question => question.Trim().Length <= QuestionPool.MaxQuestionLength)
                .WithErrorCode(QuestionErrors.TextTooLong.Code)
                .WithMessage(QuestionErrors.TextTooLong.Message));

        RuleFor(command => command.AskedBy)
            .Must(askedBy => askedBy is null || askedBy.Trim().Length <= QuestionPool.MaxAskedByLength)
            .WithErrorCode(QuestionErrors.AskedByTooLong.Code)
            .WithMessage(QuestionErrors.AskedByTooLong.Message);

        RuleFor(command => command.Church)
            .Must(church => church is null || church.Trim().Length <= QuestionDetails.MaxChurchLength)
            .WithErrorCode(QuestionErrors.ChurchTooLong.Code)
            .WithMessage(QuestionErrors.ChurchTooLong.Message);
    }
}
