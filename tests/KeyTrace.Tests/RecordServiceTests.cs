using KeyTrace.Services;
using Xunit;

namespace KeyTrace.Tests;

public sealed class RecordServiceTests
{
    [Theory]
    [InlineData(3, 4, 5)]
    [InlineData(-3, -4, 5)]
    [InlineData(0, 7, 7)]
    [InlineData(12000, 0, 12000)]
    public void MoveDistance_ComputesEuclideanDistance(int dx, int dy, double expected)
        => Assert.Equal(expected, RecordService.MoveDistance(dx, dy), 6);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(12001, 0)]
    [InlineData(20000, 20000)]
    [InlineData(-12001, 0)]
    public void MoveDistance_IgnoresZeroAndJumps(int dx, int dy)
        => Assert.Equal(0, RecordService.MoveDistance(dx, dy));
}
