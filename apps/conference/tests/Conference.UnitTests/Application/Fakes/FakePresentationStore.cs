using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Domain.Common;
using Conference.Domain.Presentations;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>One call the handler made to the store.</summary>
/// <param name="Method">The store method's name.</param>
/// <param name="Arguments">Its arguments, in order (the caller and the cancellation token excluded).</param>
/// <param name="Caller">The caller passed, if the method takes one.</param>
public sealed record StoreCall(string Method, object?[] Arguments, PresentationCaller? Caller = null)
{
    /// <summary>The cancellation token passed, so tests can check the handler hands its own on.</summary>
    public CancellationToken Token { get; init; }
}

/// <summary>
/// A store whose answers the test sets, recording every call (feature 016, analysis C1). ApplicationTests can't use the
/// real store (it lives in Infrastructure), and handler tests only need to check what the handler asks and what it
/// does with the answer. The real store is tested in InfrastructureTests.
/// </summary>
public sealed class FakePresentationStore : IPresentationStore
{
    private readonly List<StoreCall> calls = [];

    /// <summary>The snapshot every default answer carries.</summary>
    public static readonly ScreenSnapshot Snapshot = new(Guid.Parse("11111111-1111-1111-1111-111111111111"), 3, 2, null);

    /// <summary>The calls made, in order.</summary>
    public IReadOnlyList<StoreCall> Calls => calls;

    /// <summary>The upload passed to the last <see cref="StartUploadAsync"/>.</summary>
    public PresentationUpload? StartedUpload { get; private set; }

    /// <summary>The answer to <see cref="StartUploadAsync"/>.</summary>
    public StoreOutcome<UploadStartedDto> StartUploadAnswer { get; set; } = Ok(new UploadStartedDto(Guid.NewGuid()));

    /// <summary>The answer to <see cref="AddPageAsync"/>.</summary>
    public StoreOutcome<bool> AddPageAnswer { get; set; } = Ok(true);

    /// <summary>The answer to <see cref="CompleteUploadAsync"/>.</summary>
    public StoreOutcome<PresentationDto> CompleteUploadAnswer { get; set; } = Ok(SamplePresentation(), notify: true);

    /// <summary>The answer to <see cref="CancelUploadAsync"/>.</summary>
    public StoreOutcome<bool> CancelUploadAnswer { get; set; } = Ok(true);

    /// <summary>The answer to <see cref="RemoveAsync"/>.</summary>
    public StoreOutcome<bool> RemoveAnswer { get; set; } = Ok(true, notify: true);

    /// <summary>The answer to <see cref="ListAsync"/>.</summary>
    public StoreOutcome<IReadOnlyList<PresentationDto>> ListAnswer { get; set; } = Ok<IReadOnlyList<PresentationDto>>([]);

    /// <summary>The answer to <see cref="GetPageAsync"/>.</summary>
    public StoreOutcome<PresentationPageDto> GetPageAnswer { get; set; } = Ok(new PresentationPageDto(PictureKind.Jpeg, [0xFF, 0xD8, 0xFF]));

    /// <summary>The answer to <see cref="ShowAsync"/>.</summary>
    public StoreOutcome<ScreenSnapshot> ShowAnswer { get; set; } = Ok(Snapshot, notify: true);

    /// <summary>The answer to <see cref="StopAsync"/>.</summary>
    public StoreOutcome<ScreenSnapshot> StopAnswer { get; set; } = Ok(Snapshot, notify: true);

    /// <summary>The answer to <see cref="GetScreenAsync"/>.</summary>
    public StoreOutcome<ScreenSnapshot> GetScreenAnswer { get; set; } = Ok(Snapshot);

    /// <summary>A successful answer.</summary>
    public static StoreOutcome<T> Ok<T>(T value, bool notify = false) => new(Result.Success(value), Snapshot, notify);

    /// <summary>A refusal. A refusal never asks for a notification unless the test says so (a sweep).</summary>
    public static StoreOutcome<T> Refused<T>(Error error, bool notify = false) => new(Result.Failure<T>(error), Snapshot, notify);

    /// <summary>A presentation DTO for answers.</summary>
    public static PresentationDto SamplePresentation() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Maria Santos", "talk.pdf", 3, 300, DateTimeOffset.UnixEpoch, false);

    /// <summary>Makes every method answer <paramref name="error"/>, as a store whose storage is down would.</summary>
    /// <param name="error">The refusal.</param>
    public void RefuseEverything(Error error)
    {
        StartUploadAnswer = Refused<UploadStartedDto>(error);
        AddPageAnswer = Refused<bool>(error);
        CompleteUploadAnswer = Refused<PresentationDto>(error);
        CancelUploadAnswer = Refused<bool>(error);
        RemoveAnswer = Refused<bool>(error);
        ListAnswer = Refused<IReadOnlyList<PresentationDto>>(error);
        GetPageAnswer = Refused<PresentationPageDto>(error);
        ShowAnswer = Refused<ScreenSnapshot>(error);
        StopAnswer = Refused<ScreenSnapshot>(error);
        GetScreenAnswer = Refused<ScreenSnapshot>(error);
    }

    /// <inheritdoc />
    public Task<StoreOutcome<UploadStartedDto>> StartUploadAsync(PresentationUpload upload, CancellationToken cancellationToken)
    {
        StartedUpload = upload;
        return Answer(new StoreCall(nameof(StartUploadAsync), [upload]) { Token = cancellationToken }, StartUploadAnswer);
    }

    /// <inheritdoc />
    public Task<StoreOutcome<bool>> AddPageAsync(
        Guid uploadId,
        int pageNumber,
        string? contentType,
        byte[] content,
        Guid callerId,
        CancellationToken cancellationToken) =>
        Answer(new StoreCall(nameof(AddPageAsync), [uploadId, pageNumber, contentType, content, callerId]) { Token = cancellationToken }, AddPageAnswer);

    /// <inheritdoc />
    public Task<StoreOutcome<PresentationDto>> CompleteUploadAsync(Guid uploadId, Guid callerId, CancellationToken cancellationToken) =>
        Answer(new StoreCall(nameof(CompleteUploadAsync), [uploadId, callerId]) { Token = cancellationToken }, CompleteUploadAnswer);

    /// <inheritdoc />
    public Task<StoreOutcome<bool>> CancelUploadAsync(Guid uploadId, Guid callerId, CancellationToken cancellationToken) =>
        Answer(new StoreCall(nameof(CancelUploadAsync), [uploadId, callerId]) { Token = cancellationToken }, CancelUploadAnswer);

    /// <inheritdoc />
    public Task<StoreOutcome<bool>> RemoveAsync(Guid presentationId, PresentationCaller caller, CancellationToken cancellationToken) =>
        Answer(new StoreCall(nameof(RemoveAsync), [presentationId], caller) { Token = cancellationToken }, RemoveAnswer);

    /// <inheritdoc />
    public Task<StoreOutcome<IReadOnlyList<PresentationDto>>> ListAsync(PresentationCaller caller, CancellationToken cancellationToken) =>
        Answer(new StoreCall(nameof(ListAsync), [], caller) { Token = cancellationToken }, ListAnswer);

    /// <inheritdoc />
    public Task<StoreOutcome<PresentationPageDto>> GetPageAsync(
        Guid presentationId,
        int pageNumber,
        PresentationCaller caller,
        CancellationToken cancellationToken) =>
        Answer(new StoreCall(nameof(GetPageAsync), [presentationId, pageNumber], caller) { Token = cancellationToken }, GetPageAnswer);

    /// <inheritdoc />
    public Task<StoreOutcome<ScreenSnapshot>> ShowAsync(
        Guid presentationId,
        int pageNumber,
        PresentationCaller caller,
        CancellationToken cancellationToken) =>
        Answer(new StoreCall(nameof(ShowAsync), [presentationId, pageNumber], caller) { Token = cancellationToken }, ShowAnswer);

    /// <inheritdoc />
    public Task<StoreOutcome<ScreenSnapshot>> StopAsync(PresentationCaller caller, CancellationToken cancellationToken) =>
        Answer(new StoreCall(nameof(StopAsync), [], caller) { Token = cancellationToken }, StopAnswer);

    /// <inheritdoc />
    public Task<StoreOutcome<ScreenSnapshot>> GetScreenAsync(CancellationToken cancellationToken) =>
        Answer(new StoreCall(nameof(GetScreenAsync), []) { Token = cancellationToken }, GetScreenAnswer);

    private Task<StoreOutcome<T>> Answer<T>(StoreCall call, StoreOutcome<T> answer)
    {
        calls.Add(call);
        return Task.FromResult(answer);
    }
}
