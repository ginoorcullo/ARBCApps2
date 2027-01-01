namespace Identity.Application.People;

/// <summary>Someone who has a role in an app, as the others in that app may see them: ID and name only.</summary>
/// <param name="Id">The account's ID.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
public sealed record PersonDto(Guid Id, string FirstName, string LastName);
