using Conference.Application.Behaviors;
using Conference.Domain.Common;
using FluentValidation;
using MediatR;

namespace Conference.UnitTests.Application.Behaviors;

public class ValidationBehaviorTests
{
    public sealed record SampleRequest(string Name, string Email) : IRequest<Result<int>>;

    public sealed record SampleCommand(string Name) : IRequest<Result>;

    private sealed class SampleRequestValidator : AbstractValidator<SampleRequest>
    {
        public SampleRequestValidator()
        {
            RuleFor(r => r.Name).NotEmpty();
            RuleFor(r => r.Email).Must(e => e.Contains('@')).WithMessage("Email must contain @.");
        }
    }

    private sealed class SampleCommandValidator : AbstractValidator<SampleCommand>
    {
        public SampleCommandValidator() => RuleFor(c => c.Name).NotEmpty();
    }

    private sealed class CustomCodeValidator : AbstractValidator<SampleCommand>
    {
        public CustomCodeValidator() =>
            RuleFor(c => c.Name).Must(n => n == "ok").WithErrorCode("Sample.NotOk").WithMessage("Name must be ok.");
    }

    [Test]
    public async Task NoValidators_CallsNext()
    {
        ValidationBehavior<SampleRequest, Result<int>> behavior = new([]);
        bool called = false;

        Result<int> result = await behavior.Handle(new SampleRequest("", ""), _ =>
        {
            called = true;
            return Task.FromResult(Result.Success(42));
        }, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(called, Is.True);
            Assert.That(result.Value, Is.EqualTo(42));
        });
    }

    [Test]
    public async Task ValidRequest_CallsNext()
    {
        ValidationBehavior<SampleRequest, Result<int>> behavior = new([new SampleRequestValidator()]);

        Result<int> result = await behavior.Handle(
            new SampleRequest("Ana", "ana@example.com"),
            _ => Task.FromResult(Result.Success(1)),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
    }

    [Test]
    public async Task TwoInvalidFields_ReturnsBothWithoutCallingNext()
    {
        ValidationBehavior<SampleRequest, Result<int>> behavior = new([new SampleRequestValidator()]);
        bool called = false;

        Result<int> result = await behavior.Handle(new SampleRequest("", "nope"), _ =>
        {
            called = true;
            return Task.FromResult(Result.Success(1));
        }, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(called, Is.False);
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.Code, Is.EqualTo(Error.ValidationFailedCode));
            Assert.That(result.Error.FieldErrors!.Keys, Is.EquivalentTo(new[] { "name", "email" }));
        });
    }

    [Test]
    public async Task NonGenericResult_ReturnsFailure()
    {
        ValidationBehavior<SampleCommand, Result> behavior = new([new SampleCommandValidator()]);

        Result result = await behavior.Handle(
            new SampleCommand(""),
            _ => Task.FromResult(Result.Success()),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.FieldErrors!.ContainsKey("name"), Is.True);
        });
    }

    [Test]
    public async Task SingleFailureWithOwnCode_KeepsThatCode()
    {
        ValidationBehavior<SampleCommand, Result> behavior = new([new CustomCodeValidator()]);

        Result result = await behavior.Handle(
            new SampleCommand("bad"),
            _ => Task.FromResult(Result.Success()),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error.Code, Is.EqualTo("Sample.NotOk"));
            Assert.That(result.Error.FieldErrors!["name"], Is.EqualTo(new[] { "Name must be ok." }));
        });
    }
}
