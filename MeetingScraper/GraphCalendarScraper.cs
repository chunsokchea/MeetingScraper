using Azure.Identity;
using Microsoft.Graph;
using Microsoft.Graph.Models;

public sealed record MeetingItem(
    string ExternalEventId,
    string Subject,
    string? OrganizerName,
    string? OrganizerEmail,
    DateTime StartUtc,
    DateTime EndUtc,
    string? Location,
    bool IsCancelled
);

public static class GraphCalendarScraper
{
    public static async Task<List<MeetingItem>> GetMeetingsAsync(
        string tenantId,
        string clientId,
        string clientSecret,
        string userPrincipalName,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken cancellationToken = default)
    {
        var credential = new ClientSecretCredential(tenantId, clientId, clientSecret);
        var graphClient = new GraphServiceClient(credential);

        var response = await graphClient.Users[userPrincipalName].CalendarView
            .GetAsync(config =>
            {
                config.QueryParameters.StartDateTime = startUtc.UtcDateTime.ToString("o");
                config.QueryParameters.EndDateTime = endUtc.UtcDateTime.ToString("o");
                config.QueryParameters.Select = new[]
                {
                    "id", "subject", "organizer", "start", "end", "location", "isCancelled"
                };
                config.QueryParameters.Top = 200;
            }, cancellationToken);

        var results = new List<MeetingItem>();
        if (response?.Value == null)
        {
            return results;
        }

        foreach (Event ev in response.Value)
        {
            if (string.IsNullOrWhiteSpace(ev.Id))
            {
                continue;
            }

            DateTime parsedStart = DateTime.TryParse(ev.Start?.DateTime, out var s)
                ? DateTime.SpecifyKind(s, DateTimeKind.Utc)
                : DateTime.UtcNow;

            DateTime parsedEnd = DateTime.TryParse(ev.End?.DateTime, out var e)
                ? DateTime.SpecifyKind(e, DateTimeKind.Utc)
                : parsedStart;

            results.Add(new MeetingItem(
                ExternalEventId: ev.Id,
                Subject: ev.Subject ?? "(No Subject)",
                OrganizerName: ev.Organizer?.EmailAddress?.Name,
                OrganizerEmail: ev.Organizer?.EmailAddress?.Address,
                StartUtc: parsedStart,
                EndUtc: parsedEnd,
                Location: ev.Location?.DisplayName,
                IsCancelled: ev.IsCancelled ?? false
            ));
        }

        return results;
    }
}