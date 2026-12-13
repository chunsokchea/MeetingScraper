using MeetingDashboard.Models;
using Microsoft.Data.SqlClient;
using System.Data;

namespace MeetingDashboard.Services;

public sealed record DashboardSummary(
    int TotalCount,
    int ActiveCount,
    int CancelledCount,
    int TodayCount,
    DateTime? LastSyncedUtc
);

public sealed class DashboardMeetingReader(string connectionString)
{
    public async Task<List<DashboardMeetingItem>> GetMeetingsAsync(
        DateTime startUtc,
        DateTime endUtc,
        bool includeCancelled = true,
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        List<DashboardMeetingItem> results = [];

        const string sql = """
            SELECT
                Id,
                ExternalEventId,
                Subject,
                OrganizerName,
                OrganizerEmail,
                StartUtc,
                EndUtc,
                Location,
                IsCancelled,
                LastSyncedUtc
            FROM dbo.MeetingCalendar
            WHERE StartUtc >= @StartUtc
              AND StartUtc < @EndUtc
              AND (@IncludeCancelled = 1 OR IsCancelled = 0)
              AND (
                    @Search IS NULL
                    OR Subject LIKE @SearchPattern
                    OR OrganizerName LIKE @SearchPattern
                    OR OrganizerEmail LIKE @SearchPattern
                    OR Location LIKE @SearchPattern
                  )
            ORDER BY StartUtc ASC;
            """;

        string? normalizedSearch = string.IsNullOrWhiteSpace(searchText) ? null : searchText.Trim();

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@StartUtc", SqlDbType.DateTime2, 3).Value = startUtc.ToUniversalTime();
        cmd.Parameters.Add("@EndUtc", SqlDbType.DateTime2, 3).Value = endUtc.ToUniversalTime();
        cmd.Parameters.Add("@IncludeCancelled", SqlDbType.Bit).Value = includeCancelled;
        cmd.Parameters.Add("@Search", SqlDbType.NVarChar, 200).Value = (object?)normalizedSearch ?? DBNull.Value;
        cmd.Parameters.Add("@SearchPattern", SqlDbType.NVarChar, 210).Value =
            normalizedSearch is null ? DBNull.Value : $"%{normalizedSearch}%";

        await using SqlDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new DashboardMeetingItem(
                Id: reader.GetInt32(0),
                ExternalEventId: reader.GetString(1),
                Subject: reader.GetString(2),
                OrganizerName: reader.IsDBNull(3) ? null : reader.GetString(3),
                OrganizerEmail: reader.IsDBNull(4) ? null : reader.GetString(4),
                StartUtc: DateTime.SpecifyKind(reader.GetDateTime(5), DateTimeKind.Utc),
                EndUtc: DateTime.SpecifyKind(reader.GetDateTime(6), DateTimeKind.Utc),
                Location: reader.IsDBNull(7) ? null : reader.GetString(7),
                IsCancelled: reader.GetBoolean(8),
                SyncedAtUtc: DateTime.SpecifyKind(reader.GetDateTime(9), DateTimeKind.Utc)
            ));
        }

        return results;
    }

    public async Task<DashboardSummary> GetSummaryAsync(
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken = default)
    {
        DateTime todayStartUtc = DateTime.UtcNow.Date;
        DateTime todayEndUtc = todayStartUtc.AddDays(1);

        const string sql = """
            SELECT
                COUNT(*) AS TotalCount,
                SUM(CASE WHEN IsCancelled = 0 THEN 1 ELSE 0 END) AS ActiveCount,
                SUM(CASE WHEN IsCancelled = 1 THEN 1 ELSE 0 END) AS CancelledCount,
                SUM(CASE WHEN IsCancelled = 0 AND StartUtc >= @TodayStartUtc AND StartUtc < @TodayEndUtc THEN 1 ELSE 0 END) AS TodayCount,
                MAX(SyncedAtUtc) AS LastSyncedUtc
            FROM dbo.MeetingCalendar
            WHERE StartUtc >= @StartUtc
              AND StartUtc < @EndUtc;
            """;

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@StartUtc", SqlDbType.DateTime2, 3).Value = startUtc.ToUniversalTime();
        cmd.Parameters.Add("@EndUtc", SqlDbType.DateTime2, 3).Value = endUtc.ToUniversalTime();
        cmd.Parameters.Add("@TodayStartUtc", SqlDbType.DateTime2, 3).Value = todayStartUtc;
        cmd.Parameters.Add("@TodayEndUtc", SqlDbType.DateTime2, 3).Value = todayEndUtc;

        await using SqlDataReader reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new DashboardSummary(0, 0, 0, 0, null);
        }

        int total = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
        int active = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
        int cancelled = reader.IsDBNull(2) ? 0 : reader.GetInt32(2);
        int today = reader.IsDBNull(3) ? 0 : reader.GetInt32(3);
        DateTime? lastSynced = reader.IsDBNull(4)
            ? null
            : DateTime.SpecifyKind(reader.GetDateTime(4), DateTimeKind.Utc);

        return new DashboardSummary(total, active, cancelled, today, lastSynced);
    }

    public async Task<DateTime?> GetLatestSyncStampAsync(CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT MAX(LastSyncedUtc) FROM dbo.MeetingCalendar;";

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = new SqlCommand(sql, conn);
        object? result = await cmd.ExecuteScalarAsync(cancellationToken);

        if (result is null or DBNull)
        {
            return null;
        }

        return DateTime.SpecifyKind((DateTime)result, DateTimeKind.Utc);
    }
}
