namespace Conference.Application.Abstractions;

/// <summary>
/// The access token that came with the current request, so that a call to identity is made as the same person. Apart from
/// <see cref="ICurrentUser"/>, because hardly anything should get to see a token.
/// </summary>
public interface ICallerAccessToken
{
    /// <summary>The token, or <see langword="null"/> when the request has none. Never log it.</summary>
    string? Value { get; }
}
