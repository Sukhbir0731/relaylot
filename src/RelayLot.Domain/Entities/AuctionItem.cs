namespace RelayLot.Domain.Entities;

public sealed class AuctionItem
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string Category { get; private set; } = null!;
    public string Condition { get; private set; } = null!;

    private AuctionItem() { }

    public AuctionItem(
        string title,
        string description,
        string category,
        string condition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentException.ThrowIfNullOrWhiteSpace(condition);

        Id = Guid.NewGuid();
        Title = title.Trim();
        Description = description.Trim();
        Category = category.Trim();
        Condition = condition.Trim();
    }
}