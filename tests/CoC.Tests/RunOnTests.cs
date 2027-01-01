using CoC.Components.Panels;

namespace CoC.Tests;

/// <summary>The moves of an IBO or of the bots made one after another with no waiting.</summary>
public class RunOnTests
{
    private static readonly TimeSpan Plenty = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Moves_follow_one_another_until_stopped()
    {
        using var runOn = new RunOn();
        var made = 0;
        Task<bool> Move(CancellationToken stopped)
        {
            if (++made == 5)
            {
                runOn.Stop();
            }

            return Task.FromResult(true);
        }

        var running = runOn.Start(Move);
        // a second start while it is under way does nothing
        var again = runOn.Start(Move);

        Assert.True(again.IsCompleted);
        await running.WaitAsync(Plenty);
        Assert.Equal(5, made);

        // stopped, it can be started again
        made = 0;
        await runOn.Start(Move).WaitAsync(Plenty);
        Assert.Equal(5, made);
    }

    [Fact]
    public async Task A_move_that_fails_does_not_leave_it_under_way()
    {
        using var runOn = new RunOn();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => runOn.Start(_ => throw new InvalidOperationException()).WaitAsync(Plenty));

        var made = 0;
        await runOn.Start(_ =>
        {
            made++;
            runOn.Stop();
            return Task.FromResult(true);
        }).WaitAsync(Plenty);
        Assert.Equal(1, made);
    }
}
