using Microsoft.AspNetCore.Components;

namespace Serenity.Host.Ui;

/// <summary>A component that redraws at most twice a second while something it shows changed.</summary>
public abstract class LiveComponent : ComponentBase, IDisposable
{
    private readonly PeriodicTimer _timer = new(TimeSpan.FromMilliseconds(500));
    private volatile bool _dirty;

    /// <summary>Marks the component for a redraw.</summary>
    protected void MarkDirty() => _dirty = true;

    /// <inheritdoc/>
    protected override void OnInitialized() => _ = RefreshLoopAsync();

    /// <summary>Unsubscribes; override to remove event handlers, then call the base.</summary>
    /// <param name="disposing">Disposing.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private async Task RefreshLoopAsync()
    {
        try
        {
            while (await _timer.WaitForNextTickAsync().ConfigureAwait(false))
            {
                if (_dirty)
                {
                    _dirty = false;
                    await InvokeAsync(StateHasChanged).ConfigureAwait(false);
                }
            }
        }
        catch (ObjectDisposedException)
        {
        }
    }
}
