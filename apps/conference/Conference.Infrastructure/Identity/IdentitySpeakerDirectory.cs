using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Domain.Presentations;
using Conference.Domain.References;
using Microsoft.Extensions.Logging;
using Shared.Domain;

namespace Conference.Infrastructure.Identity;

/// <summary>
/// Asks identity who the Speakers are, with the caller's own access token. That needs no secret between the two services,
/// and identity can decide by itself whether this person may see the names.
/// </summary>
/// <param name="client">A client with identity's address and the longest wait.</param>
/// <param name="callerToken">The caller's access token.</param>
/// <param name="logger">Records why there was no usable answer, never the token.</param>
public sealed class IdentitySpeakerDirectory(
    HttpClient client,
    ICallerAccessToken callerToken,
    ILogger<IdentitySpeakerDirectory> logger) : ISpeakerDirectory
{
    /// <summary>The name its client is registered under.</summary>
    public const string ClientName = "identity";

    /// <summary>
    /// How long to wait for the whole answer. Identity may need longer to wake up, but the page then says so and can be
    /// tried again, instead of seeming stuck.
    /// </summary>
    public static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(20);

    private const string Address = $"api/identity/apps/{HubApp.Code}/people?role={nameof(AccessId.Speaker)}";

    // Strict: an answer with a missing ID or name is refused instead of showing a Speaker without a name.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SpeakerDto>>> ListSpeakersAsync(CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, Address);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", callerToken.Value);

        try
        {
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                logger.LogWarning("Identity answered {Status} when asked for the Speakers.", (int)response.StatusCode);
                return Unavailable();
            }

            byte[] body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (JsonSerializer.Deserialize<Person[]>(body, Json) is not Person[] people)
            {
                logger.LogWarning("Identity's list of Speakers was empty text instead of a list.");
                return Unavailable();
            }

            return Result.Success<IReadOnlyList<SpeakerDto>>(
                people.Select(person => new SpeakerDto(person.Id, person.FirstName, person.LastName)).ToList());
        }
        catch (JsonException)
        {
            logger.LogWarning("Identity's list of Speakers couldn't be read.");
            return Unavailable();
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning("Identity couldn't be reached for the Speakers: {Reason}.", exception.HttpRequestError);
            return Unavailable();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The client's own time limit. When the caller went away, the exception goes on as usual.
            logger.LogWarning("Identity didn't answer within {Seconds} seconds when asked for the Speakers.", client.Timeout.TotalSeconds);
            return Unavailable();
        }
    }

    private static Result<IReadOnlyList<SpeakerDto>> Unavailable() =>
        Result.Failure<IReadOnlyList<SpeakerDto>>(SpeakerErrors.Unavailable);

    /// <summary>One entry of identity's answer.</summary>
    private sealed record Person(Guid Id, string FirstName, string LastName);
}
