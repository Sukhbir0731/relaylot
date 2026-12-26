using Microsoft.AspNetCore.Components;

namespace RelayLot.Web.Services;

public abstract class LiveAuctionPage
    : ComponentBase, IAsyncDisposable
{
    [Inject]
    protected AuctionLiveFeed Feed { get; set; } = default!;

    private readonly CancellationTokenSource _lifetime = new();

    private Task? _feedTask;

    protected bool IsLive { get; private set; }

    protected bool IsDisposed { get; private set; }

    protected CancellationToken PageToken => _lifetime.Token;

    protected abstract Task RefreshAsync();

    protected override void OnAfterRender(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        _feedTask = Feed.RunAsync(
            live => InvokeAsync(async () =>
            {
                if (IsDisposed)
                {
                    return;
                }

                IsLive = live;

                await RefreshAsync();

                if (!IsDisposed)
                {
                    StateHasChanged();
                }
            }),
            PageToken);
    }

    public virtual async ValueTask DisposeAsync()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;

        _lifetime.Cancel();

        try
        {
            if (_feedTask is not null)
            {
                await _feedTask;
            }
        }
        finally
        {
            _lifetime.Dispose();
        }
    }
}