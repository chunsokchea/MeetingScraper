using System.Data;
using Azure.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Graph;
using Microsoft.Graph.Models;

public sealed record MeetingRecord(
    string ExternalEventId,
    string Subject,
    string? OrganizerName,
    string? OrganizerEmail,
    DateTime StartUtc,
    DateTime EndUtc,
    string? Location,
    bool IsCancelled
);

public static class OutlookToSqlScraper
{
    public static async Task<List<MeetingRecord>> FetchMeetingsAsync(
        string tenantId,
        string clientId,
        string clientSecret,
        string mailboxUser,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken = default)
    {
        List<MeetingRecord> results = [];

        var credential = new ClientSecretCredential(tenantId, clientId, clientSecret);
        var graphClient = new GraphServiceClient(credential);

        EventCollectionResponse? response = await graphClient.Users[mailboxUser].CalendarView
            .GetAsync(config =>
            {
                config.QueryParameters.StartDateTime = startUtc.ToUniversalTime().ToString("o");
                config.QueryParameters.EndDateTime = endUtc.ToUniversalTime().ToString("o");
                config.QueryParameters.Select = ["id", "subject", "organizer", "start", "end", "location", "isCancelled"];
                config.QueryParameters.Top = 200;
            }, cancellationToken);

        if (response?.Value is null)
        {
            return results;
        }

        foreach (Event ev in response.Value)
        {
            if (string.IsNullOrWhiteSpace(ev.Id))
            {
                continue;
            }

            DateTime parsedStart = DateTime.TryParse(ev.Start?.DateTime, out DateTime s)
                ? DateTime.SpecifyKind(s, DateTimeKind.Utc)
                : DateTime.UtcNow;

            DateTime parsedEnd = DateTime.TryParse(ev.End?.DateTime, out DateTime e)
                ? DateTime.SpecifyKind(e, DateTimeKind.Utc)
                : parsedStart;

            results.Add(new MeetingRecord(
                ExternalEventId: ev.Id,
                Subject: string.IsNullOrWhiteSpace(ev.Subject) ? "(No Subject)" : ev.Subject,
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

    public static async Task<int> InsertOrUpdateMeetingsAsync(
        string sqlConnectionString,
        IEnumerable<MeetingRecord> meetings,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            IF EXISTS (SELECT 1 FROM dbo.MeetingCalendar WHERE ExternalEventId = @ExternalEventId)
            BEGIN
                UPDATE dbo.MeetingCalendar
                SET Subject = @Subject,
                    OrganizerName = @OrganizerName,
                    OrganizerEmail = @OrganizerEmail,
                    StartUtc = @StartUtc,
                    EndUtc = @EndUtc,
                    Location = @Location,
                    IsCancelled = @IsCancelled,
                    LastSyncedUtc = SYSUTCDATETIME()
                WHERE ExternalEventId = @ExternalEventId;
            END
            ELSE
            BEGIN
                INSERT INTO dbo.MeetingCalendar
                    (ExternalEventId, Subject, OrganizerName, OrganizerEmail, StartUtc, EndUtc, Location, IsCancelled)
                VALUES
                    (@ExternalEventId, @Subject, @OrganizerName, @OrganizerEmail, @StartUtc, @EndUtc, @Location, @IsCancelled);
            END
            """;

        int affectedRows = 0;

        await using var conn = new SqlConnection(sqlConnectionString);
        await conn.OpenAsync(cancellationToken);

        foreach (MeetingRecord item in meetings)
        {
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@ExternalEventId", SqlDbType.NVarChar, 255).Value = item.ExternalEventId;
            cmd.Parameters.Add("@Subject", SqlDbType.NVarChar, 500).Value = item.Subject;
            cmd.Parameters.Add("@OrganizerName", SqlDbType.NVarChar, 255).Value = (object?)item.OrganizerName ?? DBNull.Value;
            cmd.Parameters.Add("@OrganizerEmail", SqlDbType.NVarChar, 255).Value = (object?)item.OrganizerEmail ?? DBNull.Value;
            cmd.Parameters.Add("@StartUtc", SqlDbType.DateTime2, 3).Value = item.StartUtc;
            cmd.Parameters.Add("@EndUtc", SqlDbType.DateTime2, 3).Value = item.EndUtc;
            cmd.Parameters.Add("@Location", SqlDbType.NVarChar, 500).Value = (object?)item.Location ?? DBNull.Value;
            cmd.Parameters.Add("@IsCancelled", SqlDbType.Bit).Value = item.IsCancelled;

            affectedRows += await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        return affectedRows;
    }
}