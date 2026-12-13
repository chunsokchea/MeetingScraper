namespace MeetingDashboard.Services;
public sealed class MeetingSyncNotifier
{
    public event Func<Task>? OnMeetingsChanged;

    public async Task NotifyChangedAsync()
    {
        Func<Task>? handlers = OnMeetingsChanged;
        if (handlers is null)
        {
            return;
        }

        foreach (Func<Task> handler in handlers.GetInvocationList().Cast<Func<Task>>())
        {
            await handler();
        }
    }
}