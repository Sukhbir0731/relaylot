using RelayLot.Simulator.Strategies;
using Xunit;

namespace RelayLot.SimulatorTests;

public sealed class BidderProfileFactoryTests
{
    [Fact]
    public void Create_GeneratesTenUniqueDemoAccounts()
    {
        var profiles = BidderProfileFactory.Create(10);

        Assert.Equal(10, profiles.Count);
        Assert.Equal(10, profiles.Select(p => p.Email).Distinct().Count());

        Assert.Equal(
            "bidder01@relaylot.test",
            profiles[0].Email);

        Assert.Equal(
            "bidder10@relaylot.test",
            profiles[9].Email);
    }

    [Fact]
    public void Create_IncludesAllThreeStrategies()
    {
        var profiles = BidderProfileFactory.Create(10);

        Assert.Equal(
            3,
            profiles.Select(p => p.Behavior).Distinct().Count());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Create_InvalidCount_Throws(int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => BidderProfileFactory.Create(count));
    }
}