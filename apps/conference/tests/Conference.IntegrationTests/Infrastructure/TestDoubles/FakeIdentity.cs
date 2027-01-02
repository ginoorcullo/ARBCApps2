using System.Net;
using System.Net.Http.Json;
using Conference.Application.Presentations;

namespace Conference.IntegrationTests.Infrastructure.TestDoubles;

/// <summary>
/// Stands in for the identity service and remembers what it was asked. It starts out of reach, so a test that sets no answer
/// also shows that Conference doesn't need identity there.
/// </summary>
public sealed class FakeIdentity : HttpMessageHandler
{
    private readonly List<IdentityRequest> _requests = [];

    /// <summary>What it does with a request. Out of reach by default.</summary>
    public Func<CancellationToken, Task<HttpResponseMessage>> Answer { get; set; } = _ =>
        throw new HttpRequestException(HttpRequestError.ConnectionError, "Identity is out of reach in this test.");

    /// <summary>The requests so far, in order.</summary>
    public IReadOnlyList<IdentityRequest> Requests
    {
        get
        {
            lock (_requests)
            {
                return [.. _requests];
            }
        }
    }

    /// <summary>Makes it answer with these Speakers, in this order.</summary>
    /// <param name="speakers">The Speakers.</param>
    public void HasSpeakers(params SpeakerDto[] speakers) =>
        Answer = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            // The names of identity's answer, written out, so a renamed property in Conference is noticed.
            Content = JsonContent.Create(speakers.Select(speaker => new
            {
                id = speaker.Id,
                firstName = speaker.FirstName,
                lastName = speaker.LastName,
            })),
        });

    /// <summary>Makes it answer with this status and text.</summary>
    /// <param name="status">The status.</param>
    /// <param name="body">The text of the answer.</param>
    public void Answers(HttpStatusCode status, string body = "") =>
        Answer = _ => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });

    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (_requests)
        {
            _requests.Add(new IdentityRequest(request.Method, request.RequestUri, request.Headers.Authorization?.ToString()));
        }

        return Answer(cancellationToken);
    }
}

/// <summary>One request that reached <see cref="FakeIdentity"/>.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Address">The full address.</param>
/// <param name="Authorization">The <c>Authorization</c> header, if any.</param>
public sealed record IdentityRequest(HttpMethod Method, Uri? Address, string? Authorization);
