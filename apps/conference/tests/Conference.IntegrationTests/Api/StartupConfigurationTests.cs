using System.Net;
using Conference.Api.Presentations;
using Conference.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Conference.IntegrationTests.Api;

/// <summary>The API must refuse to start when a required setting is missing or unsafe (FR-033, FR-036).</summary>
public class StartupConfigurationTests
{
    [Test]
    public void MissingDefaultConnection_RefusesToStart()
    {
        string message = StartupFailureMessage(new() { ["ConnectionStrings:Default"] = "" });

        Assert.That(message, Does.Contain("ConnectionStrings:Default is not set"));
    }

    [Test]
    public void UnencryptedDefaultConnection_RefusesToStart()
    {
        string message = StartupFailureMessage(new()
        {
            ["ConnectionStrings:Default"] = "Host=localhost;Database=x;Username=x;Password=x;SSL Mode=Disable",
        });

        Assert.That(message, Does.Contain("must use SSL Mode=Require"));
    }

    [Test]
    public void QueueLimitBelowOne_RefusesToStart()
    {
        string message = StartupFailureMessage(new() { ["Queue:MaxActiveEntries"] = "0" });

        Assert.That(message, Does.Contain("Queue:MaxActiveEntries must be a whole number of at least 1."));
    }

    [TestCase("PerGuestPermitLimit")]
    [TestCase("PerNetworkPermitLimit")]
    [TestCase("WindowSeconds")]
    public void SubmitLimitBelowOne_RefusesToStart(string setting)
    {
        string message = StartupFailureMessage(new() { [$"QuestionSubmitLimits:{setting}"] = "0" });

        Assert.That(message, Does.Contain($"QuestionSubmitLimits:{setting} must be a whole number of at least 1."));
    }

    [TestCase("MaxPages")]
    [TestCase("MaxBytesPerPage")]
    [TestCase("IdleRemovalHours")]
    [TestCase("UploadIdleMinutes")]
    public void PresentationLimitBelowOne_RefusesToStart(string setting)
    {
        string message = StartupFailureMessage(new() { [$"Presentations:{setting}"] = "0" });

        Assert.That(message, Does.Contain($"Presentations:{setting} must be a whole number of at least 1."));
    }

    [Test]
    public void PresentationLimitsThatDontNest_RefuseToStart()
    {
        string message = StartupFailureMessage(new()
        {
            ["Presentations:MaxBytesPerPage"] = "50000000",
            ["Presentations:MaxBytesPerPresentation"] = "41943040",
        });

        Assert.That(message, Does.Contain("MaxBytesPerPage must be at most MaxBytesPerPresentation"));
    }

    [Test]
    public void PresentationTotalOverR2sFreeAllowance_RefusesToStart()
    {
        string message = StartupFailureMessage(new() { ["Presentations:MaxTotalBytes"] = "10737418241" });

        Assert.That(message, Does.Contain("Presentations:MaxTotalBytes must be at most 10737418240"));
    }

    [Test]
    public void PresentationTotalAtR2sFreeAllowance_IsAllowed()
    {
        PresentationOptionsValidator validator = new();

        ValidateOptionsResult result = validator.Validate(null, new PresentationOptions { MaxTotalBytes = PresentationOptionsValidator.MaxStoredBytes });

        Assert.That(result.Succeeded, Is.True, result.FailureMessage);
    }

    [Test]
    public void PresentationDefaults_AreAWeekAndOneGigabyte()
    {
        PresentationOptions defaults = new();

        Assert.Multiple(() =>
        {
            Assert.That(defaults.IdleRemovalHours, Is.EqualTo(168));
            Assert.That(defaults.MaxTotalBytes, Is.EqualTo(1_073_741_824));
            Assert.That(new PresentationOptionsValidator().Validate(null, defaults).Succeeded, Is.True);
        });
    }

    private static readonly Dictionary<string, string?> NoPresentationStorage = new()
    {
        ["PresentationStorage:AccountId"] = "",
        ["PresentationStorage:Bucket"] = "",
        ["PresentationStorage:AccessKeyId"] = "",
        ["PresentationStorage:SecretAccessKey"] = "",
    };

    [Test]
    public void PresentationStorage_MissingOutsideDevelopment_RefusesToStart_NamingTheKeys()
    {
        string message = StartupFailureMessage(NoPresentationStorage, "Production");

        Assert.Multiple(() =>
        {
            Assert.That(message, Does.Contain("PresentationStorage:AccountId"));
            Assert.That(message, Does.Contain("PresentationStorage:Bucket"));
            Assert.That(message, Does.Contain("PresentationStorage:AccessKeyId"));
            Assert.That(message, Does.Contain("PresentationStorage:SecretAccessKey"));
        });
    }

    [Test]
    public async Task PresentationStorage_MissingInDevelopment_Starts()
    {
        using ChangedSettingsApiFactory factory = new(NoPresentationStorage);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/conference/presentations", CancellationToken.None);

        // Presentations need a Speaker or Admin, so 401 proves the app started.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public void PresentationStorage_HalfFilledInDevelopment_RefusesToStart_WithoutShowingTheValue()
    {
        Dictionary<string, string?> onlyBucket = new(NoPresentationStorage) { ["PresentationStorage:Bucket"] = "arbc-askus-presentations-dev" };

        string message = StartupFailureMessage(onlyBucket);

        Assert.Multiple(() =>
        {
            Assert.That(message, Does.Contain("PresentationStorage:SecretAccessKey"));
            Assert.That(message, Does.Contain("set all four or none"));
            Assert.That(message, Does.Not.Contain("arbc-askus-presentations-dev"));
        });
    }

    [Test]
    public void MissingHubTokenSettings_RefuseToStart()
    {
        string message = StartupFailureMessage(new() { ["HubToken:Issuer"] = "", ["HubToken:PublicKeys:0"] = null });

        Assert.That(message, Does.Contain("HubToken:Issuer").And.Contain("HubToken:PublicKeys"));
    }

    [Test]
    public void MissingIdentityAddress_RefusesToStart()
    {
        string message = StartupFailureMessage(new() { ["Identity:BaseUrl"] = "" });

        Assert.That(message, Does.Contain("Identity:BaseUrl is not set"));
    }

    [TestCase("identity.example.test")]
    [TestCase("ftp://identity.example.test")]
    [TestCase("https://identity.example.test/api")]
    [TestCase("https://identity.example.test?key=1")]
    [TestCase("https://someone:secret@identity.example.test")]
    public void UnusableIdentityAddress_RefusesToStart_WithoutShowingIt(string address)
    {
        string message = StartupFailureMessage(new() { ["Identity:BaseUrl"] = address });

        Assert.Multiple(() =>
        {
            Assert.That(message, Does.Contain("Identity:BaseUrl must be an address without a path"));
            Assert.That(message, Does.Not.Contain("identity.example.test"));
        });
    }

    [Test]
    public void PlainHttpToIdentity_OutsideDevelopment_RefusesToStart()
    {
        string message = StartupFailureMessage(new() { ["Identity:BaseUrl"] = "http://identity.example.test" }, "Production");

        Assert.That(message, Does.Contain("Identity:BaseUrl must use https outside Development."));
    }

    [TestCase("http://localhost:5175", "Development")]
    [TestCase("https://identity.example.test/", "Production")]
    public async Task UsableIdentityAddress_Starts(string address, string environment)
    {
        using ChangedSettingsApiFactory factory = new(new() { ["Identity:BaseUrl"] = address }, environment);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health", CancellationToken.None);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task ValidSettings_Starts()
    {
        using ApiFactory factory = new();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/conference/questions", CancellationToken.None);

        // Any answer from the pipeline proves the app started. Listing needs a Host or Admin, so an anonymous call is
        // refused with 401 before any database access (this factory has no real database).
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>Starts the API with one setting changed and returns the options-validation message it fails with.</summary>
    private static string StartupFailureMessage(Dictionary<string, string?> changes, string environment = "Development")
    {
        using ChangedSettingsApiFactory factory = new(changes, environment);

        Exception? exception = null;
        try
        {
            using HttpClient _ = factory.CreateClient();
        }
        catch (Exception caught)
        {
            exception = caught;
        }

        Assert.That(exception, Is.Not.Null, "Expected the API to refuse to start.");

        // Several failing settings arrive as an AggregateException; flatten it to find the validation error.
        // exception is non-null here: the Assert above stops the test otherwise.
        IEnumerable<Exception> candidates = exception is AggregateException aggregate
            ? aggregate.Flatten().InnerExceptions
            : [exception!];

        OptionsValidationException? validation = candidates.OfType<OptionsValidationException>().FirstOrDefault();
        Assert.That(validation, Is.Not.Null, $"Expected an OptionsValidationException, got: {exception}");

        // Non-null for the same reason: the Assert above stops the test otherwise.
        return validation!.Message;
    }

    /// <summary>An <see cref="ApiFactory"/> with some settings replaced, so exactly one is invalid.</summary>
    private sealed class ChangedSettingsApiFactory(Dictionary<string, string?> changes, string environment = "Development")
        : ApiFactory(environment)
    {
        protected override IDictionary<string, string?> Overrides
        {
            get
            {
                IDictionary<string, string?> settings = base.Overrides;
                foreach (KeyValuePair<string, string?> change in changes)
                {
                    settings[change.Key] = change.Value;
                }

                return settings;
            }
        }
    }
}
