using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Tests.TestUtilities;
using CoachDili.Domain.Abstractions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CoachDili.Application.Tests;

/// <summary>Verifies the decorator pipeline as wired by <see cref="DependencyInjection.AddApplication"/>.</summary>
public sealed class DependencyInjectionTests
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;
    private readonly IAppDbContext _dbContext = Substitute.For<IAppDbContext>();
    private readonly ICommandHandler<TestCommand> _commandHandler = Substitute.For<ICommandHandler<TestCommand>>();
    private readonly IQueryHandler<TestQuery, string> _queryHandler = Substitute.For<IQueryHandler<TestQuery, string>>();

    [Fact]
    public async Task CommandPipeline_InvalidCommand_StopsBeforeHandlerAndSave()
    {
        var handler = BuildProvider().GetRequiredService<ICommandHandler<TestCommand>>();

        var result = await handler.Handle(new TestCommand(""), _ct);

        result.Error.ShouldBeOfType<ValidationError>();
        await _commandHandler.DidNotReceiveWithAnyArgs().Handle(default!, Arg.Any<CancellationToken>());
        await _dbContext.DidNotReceiveWithAnyArgs().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CommandPipeline_ValidCommand_RunsHandlerThenSaves()
    {
        _commandHandler.Handle(Arg.Any<TestCommand>(), _ct).Returns(Result.Success());
        var handler = BuildProvider().GetRequiredService<ICommandHandler<TestCommand>>();

        var result = await handler.Handle(new TestCommand("Anna"), _ct);

        result.IsSuccess.ShouldBeTrue();
        Received.InOrder(() =>
        {
            _commandHandler.Handle(new TestCommand("Anna"), _ct);
            _dbContext.SaveChangesAsync(_ct);
        });
    }

    [Fact]
    public async Task QueryPipeline_ValidQuery_RunsHandlerWithoutSaving()
    {
        _queryHandler.Handle(Arg.Any<TestQuery>(), _ct).Returns(Result.Success("result"));
        var handler = BuildProvider().GetRequiredService<IQueryHandler<TestQuery, string>>();

        var result = await handler.Handle(new TestQuery("Anna"), _ct);

        result.Value.ShouldBe("result");
        await _dbContext.DidNotReceiveWithAnyArgs().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void AddApplication_DoesNotRegisterDecoratorsAsHandlers()
    {
        var handlers = BuildProvider().GetServices<ICommandHandler<TestCommand>>();

        handlers.Count().ShouldBe(1);
    }

    private IServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddScoped(_ => _dbContext);
        // Ports implemented by Infrastructure, needed by the application's own handlers.
        services.AddScoped(_ => Substitute.For<ICurrentUser>());
        services.AddScoped(_ => Substitute.For<IIdentityService>());
        services.AddScoped(_ => Substitute.For<ISignInService>());
        services.AddScoped(_ => Substitute.For<IEmailSender>());
        services.AddScoped(_ => Substitute.For<ISettingsProvider>());
        services.AddScoped(_ => Substitute.For<ICurrencyUsage>());
        services.AddScoped(_ => Substitute.For<IPaymentGateway>());
        services.AddSingleton(TimeProvider.System);
        services.AddScoped(_ => _commandHandler);
        services.AddScoped(_ => _queryHandler);
        services.AddScoped<IValidator<TestCommand>, TestCommandValidator>();
        services.AddScoped<IValidator<TestQuery>, TestQueryValidator>();

        services.AddApplication();

        var root = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        return root.CreateScope().ServiceProvider;
    }
}
