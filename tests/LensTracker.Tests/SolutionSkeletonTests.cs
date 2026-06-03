using FluentAssertions;

namespace LensTracker.Tests;

public class SolutionSkeletonTests
{
    [Fact]
    public void TestHarnessRunsOnDotNet10()
    {
        Environment.Version.Major.Should().Be(10);
    }
}
