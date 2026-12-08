using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using CoachDili.Domain.Scheduling;
using CoachDili.Domain.Settings;
using CoachDili.Infrastructure.Identity;
using CoachDili.Infrastructure.Outbox;
using CoachDili.Infrastructure.Payments;
using CoachDili.Infrastructure.Persistence.Conventions;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoachDili.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>, IAppDbContext, IDataProtectionKeyContext
{
    private const int _maxDomainEventRounds = 10;

    private readonly IDomainEventDispatcher _domainEventDispatcher;

    public AppDbContext(DbContextOptions<AppDbContext> options, IDomainEventDispatcher domainEventDispatcher)
        : this((DbContextOptions)options, domainEventDispatcher)
    {
    }

    // For derived test contexts.
    protected AppDbContext(DbContextOptions options, IDomainEventDispatcher domainEventDispatcher)
        : base(options)
    {
        _domainEventDispatcher = domainEventDispatcher;
    }

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    internal DbSet<StripeEvent> StripeEvents => Set<StripeEvent>();

    internal DbSet<StripeCustomer> StripeCustomers => Set<StripeCustomer>();

    public DbSet<Client> Clients => Set<Client>();

    public DbSet<Package> Packages => Set<Package>();

    public DbSet<ClientPackage> ClientPackages => Set<ClientPackage>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<PracticeSettings> PracticeSettings => Set<PracticeSettings>();

    public DbSet<WeeklyAvailability> WeeklyAvailability => Set<WeeklyAvailability>();

    public DbSet<TimeOff> TimeOffs => Set<TimeOff>();

    /// <summary>
    /// Saves and then dispatches domain events raised by tracked aggregates. Changes made by event handlers
    /// (e.g. outbox messages) are saved too — all within one database transaction, so either everything
    /// is committed or nothing is.
    /// </summary>
    /// <exception cref="ConstraintViolationException">An exclusion constraint (business rule backstop) was violated.</exception>
    /// <exception cref="DbUpdateConcurrencyException">A deadlock with a concurrent transaction (retry or reload).</exception>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await SaveChangesAndDispatchAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ExclusionViolation,
            ConstraintName: { } constraint,
        })
        {
            throw new ConstraintViolationException(constraint, exception);
        }
        catch (Exception exception) when (IsDeadlock(exception))
        {
            // Two transactions inserting overlapping appointments at the same moment can deadlock on the exclusion
            // constraint instead of one of them seeing the violation; PostgreSQL then aborts one of them.
            if (ChangeTracker.Entries<Appointment>().Any(e => e.State is EntityState.Added or EntityState.Modified
                && e.Entity.Status is AppointmentStatus.Scheduled or AppointmentStatus.PendingPayment))
            {
                throw new ConstraintViolationException(AppointmentErrors.NoOverlapConstraint, exception);
            }

            throw new DbUpdateConcurrencyException("A concurrent transaction caused a deadlock.", exception);
        }
    }

    private static bool IsDeadlock(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected })
            {
                return true;
            }
        }

        return false;
    }

    private async Task<int> SaveChangesAndDispatchAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
    {
        var domainEvents = TakeDomainEvents();
        if (domainEvents.Count == 0)
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        if (Database.CurrentTransaction is not null)
        {
            return await SaveAndDispatchAsync(domainEvents, acceptAllChangesOnSuccess, cancellationToken);
        }

        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        var written = await SaveAndDispatchAsync(domainEvents, acceptAllChangesOnSuccess, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return written;
    }

    /// <remarks>Synchronous saves are only supported without domain events (Data Protection uses them).</remarks>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        if (ChangeTracker.Entries<IAggregateRoot>().Any(e => e.Entity.DomainEvents.Count > 0))
        {
            throw new InvalidOperationException("Aggregates with domain events must be saved with SaveChangesAsync.");
        }

        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(Schemas.App);

        builder.Entity<ApplicationUser>(user =>
        {
            user.ToTable("users", Schemas.Identity);
            user.HasIndex(u => u.NormalizedUserName).HasDatabaseName("ix_users_normalized_user_name");
            user.HasIndex(u => u.NormalizedEmail).HasDatabaseName("ix_users_normalized_email");
        });
        builder.Entity<ApplicationRole>(role =>
        {
            role.ToTable("roles", Schemas.Identity);
            role.HasIndex(r => r.NormalizedName).HasDatabaseName("ix_roles_normalized_name");
        });
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles", Schemas.Identity);
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims", Schemas.Identity);
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins", Schemas.Identity);
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens", Schemas.Identity);
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims", Schemas.Identity);
        builder.Entity<DataProtectionKey>().ToTable("data_protection_keys", Schemas.Identity);

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.AddStronglyTypedIdConversions(typeof(IAggregateRoot).Assembly);

    private async Task<int> SaveAndDispatchAsync(
        List<IDomainEvent> domainEvents,
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken)
    {
        var written = 0;

        for (var round = 1; domainEvents.Count > 0; round++)
        {
            if (round > _maxDomainEventRounds)
            {
                throw new InvalidOperationException(
                    $"Domain event handlers were still raising events after {_maxDomainEventRounds} rounds.");
            }

            written += await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            await _domainEventDispatcher.DispatchAsync(domainEvents, cancellationToken);
            domainEvents = TakeDomainEvents();
        }

        return written + await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private List<IDomainEvent> TakeDomainEvents()
    {
        var aggregates = ChangeTracker.Entries<IAggregateRoot>()
            .Select(entry => entry.Entity)
            .Where(aggregate => aggregate.DomainEvents.Count > 0)
            .ToList();

        var domainEvents = aggregates.SelectMany(aggregate => aggregate.DomainEvents).ToList();
        aggregates.ForEach(aggregate => aggregate.ClearDomainEvents());

        return domainEvents;
    }
}
