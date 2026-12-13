using System.Data;
using Microsoft.Data.SqlClient;

public static class MeetingRepository
{
    public static async Task UpsertMeetingsAsync(
        string connectionString,
        IEnumerable<MeetingItem> meetings,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            MERGE dbo.DashboardMeetings AS target
            USING (VALUES (@ExternalEventId, @Subject, @OrganizerName, @OrganizerEmail, @StartUtc, @EndUtc, @Location, @IsCancelled))
                AS source (ExternalEventId, Subject, OrganizerName, OrganizerEmail, StartUtc, EndUtc, Location, IsCancelled)
            ON target.ExternalEventId = source.ExternalEventId
            WHEN MATCHED THEN
                UPDATE SET
                    Subject = source.Subject,
                    OrganizerName = source.OrganizerName,
                    OrganizerEmail = source.OrganizerEmail,
                    StartUtc = source.StartUtc,
                    EndUtc = source.EndUtc,
                    Location = source.Location,
                    IsCancelled = source.IsCancelled,
                    LastSyncedUtc = SYSUTCDATETIME()
            WHEN NOT MATCHED THEN
                INSERT (ExternalEventId, Subject, OrganizerName, OrganizerEmail, StartUtc, EndUtc, Location, IsCancelled)
                VALUES (source.ExternalEventId, source.Subject, source.OrganizerName, source.OrganizerEmail, source.StartUtc, source.EndUtc, source.Location, source.IsCancelled);
            """;

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(cancellationToken);

        foreach (var item in meetings)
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

            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}