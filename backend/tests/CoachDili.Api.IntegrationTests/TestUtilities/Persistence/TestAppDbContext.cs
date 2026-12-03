using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Infrastructure.Persistence;
using CoachDili.Infrastructure.Persistence.Conventions;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Api.IntegrationTests.TestUtilities.Persistence;

/// <summary>The production context plus a test aggregate, to exercise the shared save pipeline.</summary>
internal sealed class TestAppDbContext(DbContextOptions<TestAppDbContext> options, IDomainEventDispatcher dispatcher)
    : AppDbContext(options, dispatcher)
{
    public DbSet<TestAggregate> TestAggregates => Set<TestAggregate>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<TestAggregate>().Property(a => a.Name).HasMaxLength(100);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.AddStronglyTypedIdConversions(typeof(TestAggregateId).Assembly);
    }
}
