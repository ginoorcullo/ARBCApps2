using System.Security.Cryptography;
using Identity.Application;
using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Application.Auth.Login;
using Identity.Infrastructure;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Security;
using Identity.IntegrationTests.Infrastructure.TestDoubles;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shared.Application;

namespace Identity.IntegrationTests.Infrastructure;

/// <summary>Checks how AddInfrastructure wires the database context and the other services. Never connects.</summary>
public class DependencyInjectionTests
{
    private const string Placeholder = "Host=localhost;Database=x;Username=x;Password=x;SSL Mode=Require";

    private static ServiceProvider BuildProvider()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = Placeholder })
            .Build();
        using RSA rsa = RSA.Create(2048);

        ServiceCollection services = new();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(configuration);
        // The API registers these three.
        services.AddSingleton<ICurrentUser>(new TestCurrentUser(Guid.NewGuid()));
        services.AddSingleton(new AuthOptions { SigningKey = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey()) });
        services.AddSingleton<IPasswordResetSender, NullPasswordResetSender>();

        // ValidateScopes catches a scoped dependency (AuditInterceptor) being resolved from the root.
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    [Test]
    public void DbContext_UsesRetryingExecutionStrategy()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();
        IdentityDbContext context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        Assert.That(context.Database.CreateExecutionStrategy().RetriesOnFailure, Is.True);
    }

    [Test]
    public void DbContext_UsesConfiguredDefaultConnectionString()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();
        IdentityDbContext context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        Assert.That(context.Database.GetConnectionString(), Is.EqualTo(Placeholder));
    }

    [TestCase(typeof(IUserRepository))]
    [TestCase(typeof(IRefreshTokenRepository))]
    [TestCase(typeof(IPasswordResetCodeRepository))]
    [TestCase(typeof(IAppRepository))]
    [TestCase(typeof(IAccountQueries))]
    [TestCase(typeof(IAppQueries))]
    [TestCase(typeof(IUnitOfWork))]
    [TestCase(typeof(IPasswordHasher))]
    [TestCase(typeof(ISecretGenerator))]
    [TestCase(typeof(IAccessTokenIssuer))]
    [TestCase(typeof(ISecurityEventLog))]
    [TestCase(typeof(IRequestHandler<LoginCommand, Shared.Domain.Result<Identity.Application.Auth.AuthTokens>>))]
    public void EveryAbstraction_HasAnImplementation(Type service)
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        Assert.That(scope.ServiceProvider.GetService(service), Is.Not.Null);
    }

    [Test]
    public void AuditUser_IsTheCurrentUser()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        Assert.That(
            scope.ServiceProvider.GetRequiredService<IAuditUser>(),
            Is.SameAs(scope.ServiceProvider.GetRequiredService<ICurrentUser>()));
    }
}
