using Conference.Api.Http;
using Microsoft.AspNetCore.Http;

namespace Conference.IntegrationTests.Api.Http;

/// <summary>Reading an uploaded page straight into memory (feature 016, research R2, analysis U1).</summary>
public class RawBodyTests
{
    private static HttpRequest Request(byte[] body, long? declaredLength)
    {
        DefaultHttpContext context = new();
        context.Request.Body = new MemoryStream(body);
        context.Request.ContentLength = declaredLength;
        return context.Request;
    }

    [Test]
    public async Task ExactLength_IsRead()
    {
        byte[] body = [1, 2, 3, 4];

        RawBodyResult result = await RawBody.ReadExactAsync(Request(body, 4), 10, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RawBodyResult.Ok>());
        Assert.That(((RawBodyResult.Ok)result).Content, Is.EqualTo(body));
    }

    [Test]
    public async Task DeclaredAboveTheLimit_IsTooLarge_WithoutReading()
    {
        HttpRequest request = Request(new byte[11], 11);

        RawBodyResult result = await RawBody.ReadExactAsync(request, 10, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.TypeOf<RawBodyResult.TooLarge>());
            Assert.That(request.Body.Position, Is.Zero, "nothing read");
        });
    }

    [TestCase(null, 4)]
    [TestCase(0L, 0)]
    [TestCase(5L, 4)]
    [TestCase(3L, 4)]
    public async Task MissingZeroShortOrLong_IsInvalid(long? declared, int actual)
    {
        RawBodyResult result = await RawBody.ReadExactAsync(Request(new byte[actual], declared), 10, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RawBodyResult.Invalid>());
    }
}
