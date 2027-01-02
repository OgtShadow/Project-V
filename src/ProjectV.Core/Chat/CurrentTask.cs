using ProjectV.Contracts;

namespace ProjectV.Core.Chat;

/// <summary>The steps of the newest message, for the windows of the user. They are kept until the next message.</summary>
public sealed class CurrentTask(TimeProvider time)
{
    private readonly object _lock = new();
    private TaskSteps? _task;

    /// <summary>Called inside a lock, so the pictures come in order.</summary>
    public event Action<TaskSteps>? Changed;

    /// <summary>Null when nobody has said anything since the core started.</summary>
    public TaskSteps? Now { get { lock (_lock) return _task; } }

    public void Begin(string group, string task)
    {
        lock (_lock)
        {
            // Starts from the clock, so that the numbers grow also after a restart of the core.
            _task = new(Math.Max(time.GetUtcNow().ToUnixTimeMilliseconds(), _task?.Number ?? 0), group, task, TaskPhase.Working, []);
            Change(t => t);
        }
    }

    /// <returns>Index of the step for <see cref="Set"/>.</returns>
    public int Add(string title)
    {
        lock (_lock)
        {
            Change(t => t with { Steps = [.. t.Steps, new(title, StepState.Working)] });
            return _task!.Steps.Count - 1;
        }
    }

    /// <param name="question">Only for <see cref="StepState.Asking"/>.</param>
    public void Set(int step, StepState state, ChatQuestion? question = null) => Change(t => t with { Question = question, Steps = [.. t.Steps.Select((s, i) => i == step ? s with { State = state } : s)] });

    public void Stopping() => Change(t => t.Phase == TaskPhase.Working ? t with { Phase = TaskPhase.Stopping } : t);

    public void End(bool complete, ChatReply answer) =>
        Change(t => t with { Phase = complete ? TaskPhase.Done : TaskPhase.Stopped, Question = null, Answer = answer });

    private void Change(Func<TaskSteps, TaskSteps> change)
    {
        lock (_lock)
        {
            _task = change(_task!) with { Number = _task!.Number + 1 };
            Changed?.Invoke(_task);
        }
    }
}
