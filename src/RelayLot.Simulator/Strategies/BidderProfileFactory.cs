namespace RelayLot.Simulator.Strategies;

public static class BidderProfileFactory
{
    public static IReadOnlyList<BidderProfile> Create(int count)
    {
        if (count is < 1 or > 10)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        var profiles = new List<BidderProfile>(count);

        for (var i = 1; i <= count; i++)
        {
            var email = $"bidder{i:D2}@relaylot.test";

            var profile = (i % 3) switch
            {
                1 => new BidderProfile(
                    email,
                    BidderBehavior.Conservative,
                    11500 + (i * 100),
                    200_000 + (i * 10_000),
                    0.35,
                    8,
                    15),

                2 => new BidderProfile(
                    email,
                    BidderBehavior.Competitive,
                    14500 + (i * 150),
                    400_000 + (i * 10_000),
                    0.80,
                    3,
                    7),

                _ => new BidderProfile(
                    email,
                    BidderBehavior.LastMinute,
                    13000 + (i * 100),
                    300_000 + (i * 10_000),
                    0.65,
                    3,
                    6)
            };

            profiles.Add(profile);
        }

        return profiles;
    }
}