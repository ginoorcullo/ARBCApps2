using Conference.Domain.Common;

namespace Conference.UnitTests.Domain.Common;

public class ResultTests
{
    private static readonly Error SampleError = new("Sample.Failed", "Something failed.");

    [Test]
    public void Success_IsSuccessWithNoError()
    {
        Result result = Result.Success();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.IsFailure, Is.False);
            Assert.That(result.Error, Is.EqualTo(Error.None));
        });
    }

    [Test]
    public void Failure_IsFailureWithTheError()
    {
        Result result = Result.Failure(SampleError);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error, Is.EqualTo(SampleError));
        });
    }

    [Test]
    public void SuccessOfT_ExposesValue()
    {
        Result<int> result = Result.Success(42);

        Assert.That(result.Value, Is.EqualTo(42));
    }

    [Test]
    public void FailureOfT_ReadingValueThrows()
    {
        Result<int> result = Result.Failure<int>(SampleError);

        Assert.Throws<InvalidOperationException>(() => _ = result.Value);
    }

    [Test]
    public void Constructor_RefusesSuccessWithAnError()
    {
        Assert.Throws<InvalidOperationException>(() => _ = new TestResult(true, SampleError));
    }

    [Test]
    public void Constructor_RefusesFailureWithoutAnError()
    {
        Assert.Throws<InvalidOperationException>(() => _ = new TestResult(false, Error.None));
    }

    // Reaches the protected constructor so its guard can be tested directly.
    private sealed class TestResult(bool isSuccess, Error error) : Result(isSuccess, error);
}
