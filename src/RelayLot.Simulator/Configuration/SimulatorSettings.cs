namespace RelayLot.Simulator.Configuration;

public sealed class SimulatorSettings
{
    public bool Enabled { get; set; }

    public int BidderCount { get; set; } = 10;

    public string Password { get; set; } = string.Empty;

    public int? RandomSeed { get; set; }

    public void Validate()
    {
        if (!Enabled)
        {
            return;
        }

        if (BidderCount is < 1 or > 10)
        {
            throw new InvalidOperationException(
                "Simulator supports between 1 and 10 demo bidders.");
        }

        if (Password.Length < 12)
        {
            throw new InvalidOperationException(
                "Configure the demo bidder password before starting the simulator.");
        }
    }
}