using MediatR;
using Shared.Domain;

namespace Identity.Application.People.ListPeople;

/// <summary>
/// Lists who has one role in an app, for people who have a role there themselves. Conference uses it to show its Speakers.
/// </summary>
/// <param name="AppCode">The app's code.</param>
/// <param name="Role">The role's name.</param>
public sealed record ListPeopleQuery(string AppCode, string Role) : IRequest<Result<IReadOnlyList<PersonDto>>>;
