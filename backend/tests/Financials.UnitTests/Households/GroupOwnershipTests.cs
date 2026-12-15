using Financials.Domain.Common;
using Financials.Infrastructure.Households;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Financials.UnitTests.Households;

public sealed class GroupOwnershipTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly Guid firstGroup = Guid.NewGuid();
    private readonly Guid secondGroup = Guid.NewGuid();

    public GroupOwnershipTests()
    {
        connection.Open();
        using var context = CreateContext(firstGroup);
        context.Database.EnsureCreated();
    }

    private static CancellationToken Token => CancellationToken.None;

    [Fact]
    public async Task Should_AssignCurrentGroup_When_RecordIsAdded()
    {
        await using var context = CreateContext(firstGroup);
        var record = new OwnedEntity { Name = "rent", GroupId = secondGroup };

        context.Add(record);
        await context.SaveChangesAsync(Token);

        record.GroupId.ShouldBe(firstGroup);
    }

    [Fact]
    public async Task Should_HideRecords_When_TheyBelongToAnotherGroup()
    {
        var id = await AddAsync(firstGroup);

        await using var other = CreateContext(secondGroup);
        await using var owner = CreateContext(firstGroup);

        (await other.Set<OwnedEntity>().SingleOrDefaultAsync(record => record.Id == id, Token)).ShouldBeNull();
        (await owner.Set<OwnedEntity>().CountAsync(Token)).ShouldBe(1);
    }

    [Fact]
    public async Task Should_ReturnNothing_When_ThereIsNoCurrentGroup()
    {
        await AddAsync(firstGroup);

        await using var context = CreateContext(null);

        (await context.Set<OwnedEntity>().ToListAsync(Token)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task Should_Reject_When_AnotherGroupChangesTheRecord(EntityState state)
    {
        var id = await AddAsync(firstGroup);
        await using var context = CreateContext(secondGroup);
        var record = await context.Set<OwnedEntity>().IgnoreQueryFilters().SingleAsync(item => item.Id == id, Token);

        context.Entry(record).State = state;

        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(Token));
    }

    [Fact]
    public async Task Should_Reject_When_RecordIsMovedToAnotherGroup()
    {
        var id = await AddAsync(firstGroup);
        await using var context = CreateContext(firstGroup);
        var record = await context.Set<OwnedEntity>().SingleAsync(item => item.Id == id, Token);

        record.GroupId = secondGroup;

        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(Token));
    }

    [Fact]
    public async Task Should_Reject_When_RecordIsAddedWithoutGroup()
    {
        await using var context = CreateContext(null);
        context.Add(new OwnedEntity { Name = "rent" });

        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(Token));
    }

    public void Dispose() => connection.Dispose();

    private async Task<Guid> AddAsync(Guid group)
    {
        await using var context = CreateContext(group);
        var record = new OwnedEntity { Name = "rent" };
        context.Add(record);
        await context.SaveChangesAsync(Token);
        return record.Id;
    }

    private OwnedContext CreateContext(Guid? group)
    {
        var currentGroup = new CurrentGroup { Id = group };
        var options = new DbContextOptionsBuilder<OwnedContext>()
            .UseSqlite(connection)
            .AddInterceptors(new GroupOwnershipInterceptor(currentGroup))
            .Options;

        return new OwnedContext(options, currentGroup);
    }

    private sealed class OwnedContext(DbContextOptions<OwnedContext> options, CurrentGroup currentGroup)
        : DbContext(options), IGroupScopedContext
    {
        public Guid? CurrentGroupId => currentGroup.Id;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<OwnedEntity>();
            modelBuilder.ApplyGroupOwnership(this);
        }
    }

    private sealed class OwnedEntity : BasicEntity, IGroupOwned
    {
        public Guid GroupId { get; set; }

        public required string Name { get; init; }
    }
}
