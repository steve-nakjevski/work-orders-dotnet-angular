using System.Text.Json;

namespace WorkOrders.Api.Tests.Dashboard;

/// <summary>
/// The address of the dashboard, and the parts of its answer as short texts,
/// so a test compares a whole card or chart in one line.
/// </summary>
internal static class DashboardAnswer
{
    public const string Url = "/api/dashboard";

    /// <summary>"new:3", in the order of the answer.</summary>
    public static string[] OpenCounts(JsonElement answer) =>
        [.. answer.GetProperty("open").EnumerateArray()
            .Select(open => $"{open.GetProperty("status").GetString()}:{open.GetProperty("count").GetInt32()}")];

    /// <summary>"2026-03-30 to 2026-04-05: 9, today 2"</summary>
    public static string DueThisWeek(JsonElement answer)
    {
        var week = answer.GetProperty("dueThisWeek");
        return $"{week.GetProperty("from").GetString()} to {week.GetProperty("to").GetString()}: "
            + $"{week.GetProperty("count").GetInt32()}, today {week.GetProperty("dueToday").GetInt32()}";
    }

    /// <summary>"2 of 5": two of the five orders with a due date were on time.</summary>
    public static string DoneOnTime(JsonElement answer)
    {
        var done = answer.GetProperty("doneOnTime");
        return $"{done.GetProperty("onTime").GetInt32()} of {done.GetProperty("withDueDate").GetInt32()}";
    }

    /// <summary>"2026-03-30 to 2026-04-05: 10", the oldest week first.</summary>
    public static string[] Weeks(JsonElement answer) =>
        [.. answer.GetProperty("completedPerWeek").EnumerateArray().Select(week =>
            $"{week.GetProperty("from").GetString()} to {week.GetProperty("to").GetString()}: {week.GetProperty("count").GetInt32()}")];

    public static int[] WeekCounts(JsonElement answer) =>
        [.. answer.GetProperty("completedPerWeek").EnumerateArray().Select(week => week.GetProperty("count").GetInt32())];

    /// <summary>"Lena Brandt: 7", in the order of the answer.</summary>
    public static string[] Bars(JsonElement answer) =>
        [.. answer.GetProperty("openPerTechnician").EnumerateArray()
            .Select(bar => $"{bar.GetProperty("name").GetString()}: {bar.GetProperty("count").GetInt32()}")];

    public static string[] DueDates(JsonElement answer) =>
        [.. answer.GetProperty("needsAttention").EnumerateArray().Select(row => row.GetProperty("dueDate").GetString()!)];
}
