namespace MeetingDashboard.Models;
public sealed record DashboardMeetingItem(
    int Id,
    string ExternalEventId,
    string Subject,
    string? OrganizerName,
    string? OrganizerEmail,
    DateTime StartUtc,
    DateTime EndUtc,
    string? Location,
    bool IsCancelled,
    DateTime SyncedAtUtc)
{
    public DateTime StartLocal => StartUtc.ToLocalTime();
    public DateTime EndLocal => EndUtc.ToLocalTime();
    public TimeSpan Duration => EndUtc > StartUtc ? EndUtc - StartUtc : TimeSpan.Zero;
    public string OrganizerDisplay => !string.IsNullOrWhiteSpace(OrganizerName)
        ? OrganizerName
        : (!string.IsNullOrWhiteSpace(OrganizerEmail) ? OrganizerEmail : "-");

    public bool IsUpcoming(DateTime nowUtc) => !IsCancelled && StartUtc >= nowUtc;
    public bool IsInProgress(DateTime nowUtc) => !IsCancelled && StartUtc <= nowUtc && EndUtc > nowUtc;
}