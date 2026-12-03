using Shouldly;

namespace CoachDili.Domain.Tests.Abstractions;

public sealed class StronglyTypedIdTests
{
    [Fact]
    public void New_CreatesVersion7Guid()
    {
        var id = TestId.New();

        id.Value.Version.ShouldBe(7);
    }

    [Fact]
    public void New_CalledTwice_CreatesDistinctIds()
    {
        TestId.New().ShouldNotBe(TestId.New());
    }

    [Fact]
    public void From_SameGuid_CreatesEqualIds()
    {
        var guid = Guid.CreateVersion7();

        TestId.From(guid).ShouldBe(TestId.From(guid));
    }
}
