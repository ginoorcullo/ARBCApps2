using Conference.Application.Behaviors;
using Conference.Application.Display;
using Conference.Application.Display.GetDisplay;
using Conference.Application.Display.GetDisplaySwitch;
using Conference.Application.Display.SetDisplaySwitch;
using Conference.Application.Questions;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.Questions;

namespace Conference.UnitTests.Application.Display;

public class DisplayHandlerTests
{
    private QuestionTestContext _context = null!; // Assigned in SetUp before every test.

    [SetUp]
    public void SetUp() => _context = new QuestionTestContext();

    private SetDisplaySwitchCommandHandler SetHandler() => new(_context.States, _context.UnitOfWork, _context.Notifier);

    // ---------- live updates (feature 014) ----------

    [Test]
    public async Task SetSwitch_Saved_SignalsTheNewPosition()
    {
        await SetHandler().Handle(new SetDisplaySwitchCommand(true), CancellationToken.None);
        await SetHandler().Handle(new SetDisplaySwitchCommand(false), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.EqualTo(new[] { QuestionsChange.Display(true), QuestionsChange.Display(false) }));
    }

    [Test]
    public async Task SetSwitch_FailedSave_SignalsNothing()
    {
        _context.UnitOfWork.FailWith = QuestionErrors.QueueChanged;

        await SetHandler().Handle(new SetDisplaySwitchCommand(true), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.Empty);
    }

    [Test]
    public async Task GetDisplay_ReturnsWhatTheQueryReturns()
    {
        _context.Queries.Display = new DisplayDto(true, true, "How do I deploy?", "Ana");

        Result<DisplayDto> result = await new GetDisplayQueryHandler(_context.Queries).Handle(new GetDisplayQuery(), CancellationToken.None);

        Assert.That(result.Value, Is.EqualTo(new DisplayDto(true, true, "How do I deploy?", "Ana")));
    }

    [Test]
    public void NotShowing_CarriesTheSwitchPosition_AndNoQuestionData()
    {
        DisplayDto liveEmpty = DisplayDto.NotShowing(isLive: true);
        DisplayDto off = DisplayDto.NotShowing(isLive: false);

        Assert.Multiple(() =>
        {
            Assert.That(liveEmpty, Is.EqualTo(new DisplayDto(false, true, null, null)));
            Assert.That(off, Is.EqualTo(new DisplayDto(false, false, null, null)));
        });
    }

    [Test]
    public async Task GetSwitch_ReturnsWhatTheQueryReturns()
    {
        _context.Queries.Switch = new DisplaySwitchDto(true);

        Result<DisplaySwitchDto> result =
            await new GetDisplaySwitchQueryHandler(_context.Queries).Handle(new GetDisplaySwitchQuery(), CancellationToken.None);

        Assert.That(result.Value.IsLive, Is.True);
    }

    [Test]
    public async Task SetSwitch_Live_ThenOff_SetsTheStateAndSavesEachTime()
    {
        Result<DisplaySwitchDto> live = await SetHandler().Handle(new SetDisplaySwitchCommand(true), CancellationToken.None);
        bool stateAfterLive = _context.States.State.IsDisplayLive;
        Result<DisplaySwitchDto> off = await SetHandler().Handle(new SetDisplaySwitchCommand(false), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(live.Value.IsLive, Is.True);
            Assert.That(stateAfterLive, Is.True);
            Assert.That(off.Value.IsLive, Is.False);
            Assert.That(_context.States.State.IsDisplayLive, Is.False);
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(2));
            Assert.That(_context.States.State.Version, Is.Zero, "the switch never versions the queue");
        });
    }

    [Test]
    public async Task SetSwitch_SaveConflict_IsPassedThrough()
    {
        _context.UnitOfWork.FailWith = QuestionErrors.QueueChanged;

        Result<DisplaySwitchDto> result = await SetHandler().Handle(new SetDisplaySwitchCommand(true), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(QuestionErrors.QueueChanged));
    }

    [Test]
    public async Task SetSwitch_MissingIsLive_IsRefusedByTheValidator()
    {
        ValidationBehavior<SetDisplaySwitchCommand, Result<DisplaySwitchDto>> behavior = new([new SetDisplaySwitchCommandValidator()]);

        Result<DisplaySwitchDto> result = await behavior.Handle(
            new SetDisplaySwitchCommand(null),
            _ => throw new AssertionException("The handler must not run for invalid input."),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error.Code, Is.EqualTo(Error.ValidationFailedCode));
            Assert.That(result.Error.FieldErrors?.Keys, Is.EquivalentTo(new[] { "isLive" }));
        });
    }
}
