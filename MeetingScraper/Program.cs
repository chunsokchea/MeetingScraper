//Console.WriteLine("Hello, World!");
using Microsoft.Extensions.Configuration;
using System.Data;
using Microsoft.Data.SqlClient;

const string sqlConnectionString =
    "Server=csc-lab;Database=GeneralTasks;User Id=sa;Password=@B05061990;TrustServerCertificate=True;";

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
    Console.WriteLine("Stopping sync loop...");
};

using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

Console.WriteLine("Starting meeting calendar sync loop (every 1 minute). Press Ctrl+C to stop.");

// Run immediately on startup, then every 60 seconds
await RunSyncCycleAsync(sqlConnectionString, cts.Token);

try
{
    while (await timer.WaitForNextTickAsync(cts.Token))
    {
        await RunSyncCycleAsync(sqlConnectionString, cts.Token);
    }
}
catch (OperationCanceledException)
{
    // Clean shutdown on Ctrl+C
}

static List<MeetingRecord> CreateOneMonthSampleMeetings(DateTime? anchorUtc = null)
{
    DateTime startAnchor = (anchorUtc ?? DateTime.UtcNow).ToUniversalTime().Date;
    List<MeetingRecord> meetings = [];

    for (int dayOffset = 0; dayOffset < 30; dayOffset++)
    {
        DateTime day = startAnchor.AddDays(dayOffset);
        DayOfWeek dow = day.DayOfWeek;

        // Skip weekends for weekday standups and reviews
        if (dow is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
        {
            DateTime standupStart = day.AddHours(2); // 02:00 UTC
            meetings.Add(new MeetingRecord(
                ExternalEventId: $"SAMPLE-STANDUP-{day:yyyyMMdd}",
                Subject: "Daily Ops & DB Standup",
                OrganizerName: "Sokchea Chun",
                OrganizerEmail: "sokchea.chun@example.com",
                StartUtc: standupStart,
                EndUtc: standupStart.AddMinutes(30),
                Location: "Microsoft Teams",
                IsCancelled: false
            ));
        }

        // Weekly Wednesday architecture & dashboard sync
        if (dow == DayOfWeek.Wednesday)
        {
            DateTime syncStart = day.AddHours(7); // 07:00 UTC
            meetings.Add(new MeetingRecord(
                ExternalEventId: $"SAMPLE-WED-SYNC-{day:yyyyMMdd}",
                Subject: "Weekly Infrastructure & Dashboard Sync",
                OrganizerName: "Platform Lead",
                OrganizerEmail: "platform.lead@example.com",
                StartUtc: syncStart,
                EndUtc: syncStart.AddHours(1),
                Location: "Conference Room A / Teams",
                IsCancelled: dayOffset == 10 // Example cancelled occurrence
            ));
        }

        // Every 5 days: maintenance or release window
        if (dayOffset % 5 == 0)
        {
            DateTime maintStart = day.AddHours(15); // 15:00 UTC
            meetings.Add(new MeetingRecord(
                ExternalEventId: $"SAMPLE-MAINT-{day:yyyyMMdd}",
                Subject: dayOffset % 10 == 0
                    ? "Database Index & Partition Health Check"
                    : "Scheduled Service & Firewall Maintenance",
                OrganizerName: "DBA & NetOps",
                OrganizerEmail: "netops@example.com",
                StartUtc: maintStart,
                EndUtc: maintStart.AddHours(2),
                Location: "Bridge / On-Site",
                IsCancelled: false
            ));
        }
    }

    return meetings;
}

static async Task RunSyncCycleAsync(string connectionString, CancellationToken cancellationToken)
{
    try
    {
        List<MeetingRecord> meetings = CreateOneMonthSampleMeetings(DateTime.UtcNow);

        int rowsWritten = await OutlookToSqlScraper.InsertOrUpdateMeetingsAsync(
            sqlConnectionString: connectionString,
            meetings: meetings,
            cancellationToken: cancellationToken
        );

        Console.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Synced {meetings.Count} sample meetings ({rowsWritten} SQL operations).");
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Sync error: {ex.Message}");
    }
}
