using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Infrastructure.Identity;
using CoachDili.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Identity;

public sealed class IdentitySeederTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _trainerEmail = "trainer@test.local";
    private const string _trainerPassword = "correct horse battery";

    [Fact]
    public async Task SeedAsync_RolesMissing_CreatesRoles()
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            foreach (var role in roles.Roles.ToList())
            {
                (await roles.DeleteAsync(role)).Succeeded.ShouldBeTrue();
            }
        }

        await SeedAsync(new SeedOptions());

        await using var verify = Factory.Services.CreateAsyncScope();
        var roleManager = verify.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        roleManager.Roles.Select(r => r.Name).ToList().ShouldBe(Roles.All, ignoreOrder: true);
    }

    [Fact]
    public async Task SeedAsync_WithoutTrainerConfiguration_CreatesNoUser()
    {
        await SeedAsync(new SeedOptions { TrainerEmail = _trainerEmail });

        await using var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().Users.ShouldBeEmpty();
    }

    [Fact]
    public async Task SeedAsync_TrainerConfigured_CreatesConfirmedTrainer()
    {
        await SeedAsync(new SeedOptions { TrainerEmail = _trainerEmail, TrainerPassword = _trainerPassword });

        await using var scope = Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var trainer = (await users.FindByEmailAsync(_trainerEmail)).ShouldNotBeNull();
        trainer.EmailConfirmed.ShouldBeTrue();
        (await users.IsInRoleAsync(trainer, Roles.Trainer)).ShouldBeTrue();
        (await users.CheckPasswordAsync(trainer, _trainerPassword)).ShouldBeTrue();
    }

    [Fact]
    public async Task SeedAsync_TrainerExists_LeavesTrainerUnchanged()
    {
        await SeedAsync(new SeedOptions { TrainerEmail = _trainerEmail, TrainerPassword = _trainerPassword });

        await SeedAsync(new SeedOptions { TrainerEmail = _trainerEmail, TrainerPassword = "a different password" });

        await using var scope = Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        users.Users.Count().ShouldBe(1);
        (await users.CheckPasswordAsync((await users.FindByEmailAsync(_trainerEmail))!, _trainerPassword)).ShouldBeTrue();
    }

    [Fact]
    public async Task SeedAsync_PasswordShorterThanTenCharacters_ThrowsWithoutCreatingTrainer()
    {
        var exception = await Should.ThrowAsync<InvalidOperationException>(
            SeedAsync(new SeedOptions { TrainerEmail = _trainerEmail, TrainerPassword = "123456789" }));

        exception.Message.ShouldContain("PasswordTooShort");
        exception.Message.ShouldNotContain(_trainerEmail);
        await using var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().Users.ShouldBeEmpty();
    }

    private async Task SeedAsync(SeedOptions options)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var seeder = new IdentitySeeder(
            scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>(),
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            Options.Create(options),
            NullLogger<IdentitySeeder>.Instance);

        await seeder.SeedAsync(CancellationToken);
    }
}
