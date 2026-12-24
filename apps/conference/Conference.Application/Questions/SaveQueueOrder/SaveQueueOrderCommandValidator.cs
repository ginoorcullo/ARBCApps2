using Conference.Domain.Questions;
using FluentValidation;

namespace Conference.Application.Questions.SaveQueueOrder;

/// <summary>
/// Checks the shape of the request. Whether the ids match the current queue depends on the database, so
/// <see cref="QueueState.Reorder"/> checks that.
/// </summary>
public sealed class SaveQueueOrderCommandValidator : AbstractValidator<SaveQueueOrderCommand>
{
    /// <summary>Creates the rules.</summary>
    public SaveQueueOrderCommandValidator()
    {
        RuleFor(command => command.Version)
            .NotNull().WithMessage("version is required: copy it from GET /api/conference/questions/queue.")
            .GreaterThanOrEqualTo(0).WithMessage("version must be 0 or more.");

        RuleFor(command => command.QuestionIds)
            .NotNull().WithMessage("questionIds is required (an empty list for an empty queue).");

        RuleFor(command => command.QuestionIds)
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count)
            .WithErrorCode(QuestionErrors.InvalidOrder.Code)
            .WithMessage(QuestionErrors.InvalidOrder.Message);
    }
}
