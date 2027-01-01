namespace CoC.Components.Panels;

/// <summary>
/// The moves of an IBO or of the bots made one after another, with nothing waited for but the thinking: between two of
/// them there is only a breath that lets the page draw itself and take a press, as a browser has one thread for all of
/// it.
/// </summary>
internal sealed class RunOn : IDisposable
{
    // about a frame: enough for a move to be drawn before the next one
    private static readonly TimeSpan Breath = TimeSpan.FromMilliseconds(15);

    // while there is no move to make, as when a player has something to decide, it only looks now and then
    private static readonly TimeSpan Look = TimeSpan.FromMilliseconds(250);

    private CancellationTokenSource? _running;

    /// <summary>
    /// Makes moves until stopped; nothing more when it is under way already. <paramref name="move"/> makes one and says
    /// whether there was one to make; it is told when to give up, which may happen while it thinks.
    /// </summary>
    public async Task Start(Func<CancellationToken, Task<bool>> move)
    {
        if (_running is not null)
        {
            return;
        }

        var running = _running = new CancellationTokenSource();
        var stopped = running.Token;
        try
        {
            var pause = Breath;
            while (true)
            {
                await Task.Delay(pause);
                if (stopped.IsCancellationRequested)
                {
                    return;
                }

                pause = await move(stopped) ? Breath : Look;
            }
        }
        finally
        {
            // also when a move has failed, so that it can be started again; a later run is left alone
            if (_running == running)
            {
                _running = null;
            }
        }
    }

    public void Stop()
    {
        _running?.Cancel();
        _running = null;
    }

    public void Dispose() => Stop();
}
