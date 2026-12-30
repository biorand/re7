using BioRand.RE7.Tests.TestInfrastructure;

namespace BioRand.RE7.Tests;

public class RunBudgetTests
{
    [Fact]
    public void Limit_IsFiveMinutes() => Assert.Equal(TimeSpan.FromMinutes(5), RunBudget.Limit);

    [Fact]
    public async Task ARunPastItsLimit_AlertsWhileItIsStillGoing()
    {
        var alerted = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var budget = new RunBudget(TimeSpan.FromMilliseconds(20), alert => alerted.TrySetResult(alert));
        budget.Started("StillRunning");
        budget.Started("Done");
        budget.Finished("Done", 1.5);

        var alert = await alerted.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Contains("TEST TIME BUDGET EXCEEDED: the run is still going after", alert);
        Assert.Contains("Tell the user", alert);
        Assert.Matches(@"Still running:\s+\S+ s  StillRunning\s+Slowest finished:\s+1\.5 s  Done", alert);
    }

    [Fact]
    public async Task ARunThatEndsPastItsLimit_AlertsAgainWithItsTotal()
    {
        var alerts = new List<string>();
        var budget = new RunBudget(TimeSpan.FromMilliseconds(20), alert => { lock (alerts) alerts.Add(alert); });

        await Task.Delay(150);
        budget.Complete();

        lock (alerts)
            Assert.Contains(alerts, x => x.Contains("TEST TIME BUDGET EXCEEDED: the run took"));
    }

    [Fact]
    public void ARunThatEndsInTime_DoesNotAlert()
    {
        var alerted = false;
        var budget = new RunBudget(TimeSpan.FromMinutes(1), _ => alerted = true);

        budget.Complete();

        Assert.False(alerted);
    }

    [Fact]
    public async Task AnAlertThatThrowsOnTheTimer_IsDropped()
    {
        var alerted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var budget = new RunBudget(TimeSpan.FromMilliseconds(20), _ =>
        {
            alerted.TrySetResult();
            throw new InvalidOperationException("the sink is gone");
        });

        await alerted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await Task.Delay(100);
    }

    [Fact]
    public void AnAlertThatThrowsAtTheEndOfTheRun_IsDropped()
    {
        var alerts = new List<string>();
        var budget = new RunBudget(Timeout.InfiniteTimeSpan, alert =>
        {
            alerts.Add(alert);
            throw new InvalidOperationException("the sink is gone");
        });

        budget.Complete();

        Assert.Contains("TEST TIME BUDGET EXCEEDED: the run took", Assert.Single(alerts));
    }
}
