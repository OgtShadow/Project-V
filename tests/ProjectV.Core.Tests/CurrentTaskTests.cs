using ProjectV.Contracts;
using ProjectV.Core.Chat;

namespace ProjectV.Core.Tests;

public class CurrentTaskTests
{
    [Fact]
    public void Every_change_gives_a_whole_newer_picture()
    {
        var task = new CurrentTask(TimeProvider.System);
        var seen = new List<TaskSteps>();
        task.Changed += seen.Add;
        Assert.Null(task.Now);

        task.Begin("g1", "posprzątaj pobrane");
        task.Set(task.Add("Plan porządków"), StepState.Done);
        var second = task.Add("Przeniesienie plików");
        task.Set(second, StepState.Asking);
        task.Stopping();
        task.Set(second, StepState.Declined);
        task.End(complete: false, new ChatReply("Przerwane."));

        Assert.Equal(seen.Select(t => t.Number).Order().Distinct(), seen.Select(t => t.Number));
        Assert.Equal(TaskPhase.Stopping, seen[^2].Phase);
        Assert.Equal(seen[^1], task.Now);
        Assert.Equal(TaskPhase.Stopped, task.Now!.Phase);
        Assert.Equal([new Step("Plan porządków", StepState.Done), new Step("Przeniesienie plików", StepState.Declined)], task.Now.Steps);

        task.Begin("g2", "która godzina");
        Assert.Empty(task.Now.Steps);
        Assert.True(seen[^1].Number > seen[^2].Number);
    }
}
