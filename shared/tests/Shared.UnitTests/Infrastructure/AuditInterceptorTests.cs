using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Shared.Application;
using Shared.Domain;
using Shared.Infrastructure;

namespace Shared.UnitTests.Infrastructure;

/// <summary>
/// The audit step fills the audit columns on every save. No database: the context has an address that is never contacted,
/// because a second interceptor ends each save right after the audit step. Entities therefore keep the state they had
/// while saving, which shows what EF Core would have written.
/// </summary>
public class AuditInterceptorTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private TestUser _user = null!;   // SetUp runs before every test.
    private TestClock _clock = null!; // Same.
    private TestDbContext _context = null!; // Same.

    [SetUp]
    public void SetUp()
    {
        _user = new TestUser { UserId = Guid.NewGuid() };
        _clock = new TestClock { Now = Start };
        _context = new TestDbContext(new AuditInterceptor(_user, _clock));
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    [TestCase(false)]
    [TestCase(true)]
    public async Task Insert_SetsAllFourValues(bool async)
    {
        Item item = new() { Name = "New" };
        _context.Add(item);

        await SaveAsync(async);

        Assert.Multiple(() =>
        {
            Assert.That(item.CreatedBy, Is.EqualTo(_user.UserId));
            Assert.That(item.UpdatedBy, Is.EqualTo(_user.UserId));
            Assert.That(item.CreatedDate, Is.EqualTo(Start.UtcDateTime));
            Assert.That(item.UpdatedDate, Is.EqualTo(Start.UtcDateTime));
            Assert.That(item.CreatedDate.Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Update_SetsOnlyTheUpdatedPair(bool async)
    {
        Item item = await SavedItemAsync();
        Guid creator = _user.UserId;

        _user.UserId = Guid.NewGuid();
        _clock.Now = Start.AddMinutes(5);
        item.Name = "Changed";
        await SaveAsync(async);

        Assert.Multiple(() =>
        {
            Assert.That(item.UpdatedBy, Is.EqualTo(_user.UserId));
            Assert.That(item.UpdatedDate, Is.EqualTo(Start.AddMinutes(5).UtcDateTime));
            Assert.That(item.CreatedBy, Is.EqualTo(creator));
            Assert.That(item.CreatedDate, Is.EqualTo(Start.UtcDateTime));
            Assert.That(SavedColumns(item), Is.EquivalentTo(new[]
            {
                nameof(Item.Name), nameof(Item.UpdatedBy), nameof(Item.UpdatedDate),
            }));
        });
    }

    [Test]
    public async Task Update_NeverSavesAChangedCreatedValue()
    {
        Item item = await SavedItemAsync();

        EntityEntry<Item> entry = _context.Entry(item);
        entry.Property(nameof(Item.CreatedBy)).CurrentValue = Guid.NewGuid();
        entry.Property(nameof(Item.CreatedDate)).CurrentValue = Start.AddYears(-1).UtcDateTime;
        await SaveAsync(async: true);

        Assert.That(SavedColumns(item), Has.None.EqualTo(nameof(Item.CreatedBy)).And.None.EqualTo(nameof(Item.CreatedDate)));
    }

    [Test]
    public async Task NobodySignedIn_RecordsTheSystemIdentity()
    {
        _user.UserId = SystemIdentity.Id;
        Item item = await SavedItemAsync();

        Assert.Multiple(() =>
        {
            Assert.That(item.CreatedBy, Is.EqualTo(SystemIdentity.Id));
            Assert.That(item.UpdatedBy, Is.EqualTo(SystemIdentity.Id));
        });
    }

    /// <summary>
    /// The column types are never null, so EF Core would treat them as required anyway. This checks that the mapping says
    /// so itself (<see cref="ConfigurationSource.Explicit"/>). A bare <see cref="ModelBuilder"/> has no conventions, so
    /// it only knows the columns that ConfigureAudit names.
    /// </summary>
    [TestCase(nameof(Item.CreatedBy))]
    [TestCase(nameof(Item.CreatedDate))]
    [TestCase(nameof(Item.UpdatedBy))]
    [TestCase(nameof(Item.UpdatedDate))]
    public void ConfigureAudit_MakesTheColumnRequired(string column)
    {
        ModelBuilder model = new();
        model.Entity<Item>().ConfigureAudit();

        IConventionProperty? property = (IConventionProperty?)model.Model.FindEntityType(typeof(Item))?.FindProperty(column);

        Assert.Multiple(() =>
        {
            Assert.That(property?.IsNullable, Is.False);
            Assert.That(property?.GetIsNullableConfigurationSource(), Is.EqualTo(ConfigurationSource.Explicit));
        });
    }

    private async Task SaveAsync(bool async)
    {
        int saved = async
            ? await _context.SaveChangesAsync(CancellationToken.None)
            : _context.SaveChanges();

        Assert.That(saved, Is.EqualTo(EndSaveInterceptor.Result), "the save must end before it reaches a database");
    }

    /// <summary>An item that EF Core treats as stored: inserted, then marked as unchanged.</summary>
    private async Task<Item> SavedItemAsync()
    {
        Item item = new() { Name = "Stored" };
        _context.Add(item);
        await SaveAsync(async: true);
        _context.ChangeTracker.AcceptAllChanges();
        return item;
    }

    private IEnumerable<string> SavedColumns(Item item) =>
        _context.Entry(item).Properties.Where(property => property.IsModified).Select(property => property.Metadata.Name);

    private sealed class Item : AuditableEntity
    {
        public Guid Id { get; init; } = Guid.NewGuid();

        public string Name { get; set; } = "";
    }

    /// <summary>Knows nothing but the ID, so the audit step can't need more than that.</summary>
    private sealed class TestUser : IAuditUser
    {
        public Guid UserId { get; set; }
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class TestDbContext(AuditInterceptor audit) : DbContext
    {
        // The audit step first, then the interceptor that ends the save. The .invalid domain never exists.
        protected override void OnConfiguring(DbContextOptionsBuilder options) =>
            options.UseNpgsql("Host=database.invalid").AddInterceptors(audit, new EndSaveInterceptor());

        protected override void OnModelCreating(ModelBuilder model) => model.Entity<Item>().ConfigureAudit();
    }

    /// <summary>Ends the save with a made-up result instead of going to the database.</summary>
    private sealed class EndSaveInterceptor : SaveChangesInterceptor
    {
        public const int Result = 42;

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) =>
            InterceptionResult<int>.SuppressWithResult(Result);

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(Result));
    }
}
