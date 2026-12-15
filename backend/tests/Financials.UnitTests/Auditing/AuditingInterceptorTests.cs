using Financials.Application.Abstractions;
using Financials.Domain.Common;
using Financials.Infrastructure.Auditing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;

namespace Financials.UnitTests.Auditing;

public sealed class AuditingInterceptorTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeTimeProvider timeProvider = new(Start);

    public AuditingInterceptorTests()
    {
        connection.Open();
        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    [Fact]
    public async Task Should_SetCreationFields_When_UserCreatesRecord()
    {
        var userId = Guid.NewGuid();
        currentUser.Id.Returns(userId);
        await using var context = CreateContext();
        var entity = new SampleEntity { Name = "first" };

        context.Add(entity);
        await context.SaveChangesAsync(TestContext);

        entity.CreatedAt.ShouldBe(Start);
        entity.CreatedBy.ShouldBe(userId);
        entity.UpdatedAt.ShouldBeNull();
        entity.UpdatedBy.ShouldBeNull();
    }

    [Fact]
    public void Should_LeaveCreatorEmpty_When_ThereIsNoUser()
    {
        currentUser.Id.Returns((Guid?)null);
        using var context = CreateContext();
        var entity = new SampleEntity { Name = "first" };

        context.Add(entity);
        context.SaveChanges();

        entity.CreatedAt.ShouldBe(Start);
        entity.CreatedBy.ShouldBeNull();
    }

    [Fact]
    public async Task Should_SetUpdateFieldsAndKeepCreation_When_RecordChanges()
    {
        var creator = Guid.NewGuid();
        var editor = Guid.NewGuid();
        currentUser.Id.Returns(creator);
        await using var context = CreateContext();
        var entity = new SampleEntity { Name = "first" };
        context.Add(entity);
        await context.SaveChangesAsync(TestContext);

        currentUser.Id.Returns(editor);
        timeProvider.Advance(TimeSpan.FromHours(1));
        entity.Name = "second";
        entity.CreatedBy = editor;
        entity.CreatedAt = Start.AddYears(-1);
        await context.SaveChangesAsync(TestContext);

        await using var verification = CreateContext();
        var stored = await verification.Set<SampleEntity>().SingleAsync(TestContext);
        stored.CreatedAt.ShouldBe(Start);
        stored.CreatedBy.ShouldBe(creator);
        stored.UpdatedAt.ShouldBe(Start.AddHours(1));
        stored.UpdatedBy.ShouldBe(editor);
    }

    [Fact]
    public async Task Should_IgnoreSuppliedValues_When_RecordIsCreated()
    {
        currentUser.Id.Returns((Guid?)null);
        await using var context = CreateContext();
        var entity = new SampleEntity
        {
            Name = "forged",
            CreatedAt = Start.AddYears(-1),
            CreatedBy = Guid.NewGuid(),
            UpdatedAt = Start,
            UpdatedBy = Guid.NewGuid()
        };

        context.Add(entity);
        await context.SaveChangesAsync(TestContext);

        entity.CreatedAt.ShouldBe(Start);
        entity.CreatedBy.ShouldBeNull();
        entity.UpdatedAt.ShouldBeNull();
        entity.UpdatedBy.ShouldBeNull();
    }

    public void Dispose() => connection.Dispose();

    private static CancellationToken TestContext => CancellationToken.None;

    private SampleContext CreateContext() => new(new DbContextOptionsBuilder<SampleContext>()
        .UseSqlite(connection)
        .AddInterceptors(new AuditingInterceptor(currentUser, timeProvider))
        .Options);

    private sealed class SampleContext(DbContextOptions<SampleContext> options) : DbContext(options)
    {
        public DbSet<SampleEntity> Samples => Set<SampleEntity>();
    }

    private sealed class SampleEntity : BasicEntity
    {
        public required string Name { get; set; }
    }
}
