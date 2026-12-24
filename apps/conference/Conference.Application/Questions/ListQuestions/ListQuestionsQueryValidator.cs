using Conference.Domain.Questions;
using FluentValidation;

namespace Conference.Application.Questions.ListQuestions;

/// <summary>A given status must be one of the status names.</summary>
public sealed class ListQuestionsQueryValidator : AbstractValidator<ListQuestionsQuery>
{
    /// <summary>Creates the rule.</summary>
    public ListQuestionsQueryValidator()
    {
        RuleFor(query => query.Status)
            .Must(status => ListQuestionsQuery.ParseStatus(status) is not null)
            .When(query => query.Status is not null)
            .WithErrorCode(QuestionErrors.InvalidStatus.Code)
            .WithMessage(QuestionErrors.InvalidStatus.Message);
    }
}
