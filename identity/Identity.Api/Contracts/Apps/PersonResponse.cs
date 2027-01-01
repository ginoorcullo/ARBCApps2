using Identity.Application.People;

namespace Identity.Api.Contracts.Apps;

/// <summary>Someone who has a role in an app: ID and name only.</summary>
/// <param name="Id">The account's ID.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
public sealed record PersonResponse(Guid Id, string FirstName, string LastName)
{
    /// <summary>Maps the handler's result.</summary>
    /// <param name="person">The person.</param>
    /// <returns>The response body.</returns>
    public static PersonResponse From(PersonDto person) => new(person.Id, person.FirstName, person.LastName);
}
