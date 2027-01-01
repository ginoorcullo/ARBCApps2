using FluentValidation;

namespace Identity.Application.People.ListPeople;

/// <summary>Shape checks for <see cref="ListPeopleQuery"/>. Whether the role exists is checked by the handler.</summary>
public sealed class ListPeopleQueryValidator : AbstractValidator<ListPeopleQuery>
{
    /// <summary>Creates the rules.</summary>
    public ListPeopleQueryValidator()
    {
        RuleFor(query => query.AppCode).NotEmpty().WithMessage("App is required.");
        RuleFor(query => query.Role).NotEmpty().WithMessage("Role is required.");
    }
}
