// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Globalization;
using System.Text.RegularExpressions;

namespace hMailServer.Web.Items;

/// <summary>
/// Some programs describe a time zone in the calendar and give it a name of their own, which
/// Windows does not know. It's replaced with a known time zone with the same offsets.
/// </summary>
internal static partial class TimeZoneNames
{
    [GeneratedRegex(@"^BEGIN:VTIMEZONE.*?^END:VTIMEZONE", RegexOptions.Singleline | RegexOptions.Multiline | RegexOptions.IgnoreCase, 1000)]
    private static partial Regex Definition();

    [GeneratedRegex(@"^TZID[^:\r\n]*:([^\r\n]+)", RegexOptions.Multiline | RegexOptions.IgnoreCase, 1000)]
    private static partial Regex Name();

    [GeneratedRegex(@"^BEGIN:(STANDARD|DAYLIGHT).*?^TZOFFSETTO:([+-]\d{4})", RegexOptions.Singleline | RegexOptions.Multiline | RegexOptions.IgnoreCase, 1000)]
    private static partial Regex Offset();

    private static readonly string[] Preferred = ["Europe/Paris", "Europe/London", "America/New_York", "America/Chicago", "America/Denver", "America/Los_Angeles"];

    public static string Replace(string content)
    {
        if (!content.Contains("BEGIN:VTIMEZONE", StringComparison.OrdinalIgnoreCase))
            return content;

        // Long lines are continued on the next one.
        string text = content.Replace("\r\n ", "").Replace("\r\n\t", "").Replace("\n ", "").Replace("\n\t", "");

        foreach (Match definition in Definition().Matches(text).Take(10))
        {
            string name = Name().Match(definition.Value).Groups[1].Value.Trim();
            if (name.Length is 0 or > 200 || CalendarItem.IsTimeZone(name) || Find(definition.Value) is not string known)
                continue;

            content = text = text.Replace("TZID=\"" + name + "\"", "TZID=" + known).Replace("TZID=" + name + ":", "TZID=" + known + ":")
                .Replace("TZID=" + name + ";", "TZID=" + known + ";").Replace("TZID:" + name, "TZID:" + known);
        }

        return content;
    }

    private static string? Find(string definition)
    {
        TimeSpan? standard = null, daylight = null;

        foreach (Match match in Offset().Matches(definition))
        {
            string text = match.Groups[2].Value;
            var offset = new TimeSpan(int.Parse(text[1..3], CultureInfo.InvariantCulture), int.Parse(text[3..5], CultureInfo.InvariantCulture), 0);
            if (text[0] == '-')
                offset = -offset;

            if (match.Groups[1].Value.Equals("DAYLIGHT", StringComparison.OrdinalIgnoreCase))
                daylight = offset;
            else
                standard = offset;
        }

        if (standard == null)
            return null;
        if (daylight == null && standard == TimeSpan.Zero)
            return "UTC";

        int year = DateTime.UtcNow.Year;

        bool IsSame(TimeZoneInfo zone)
        {
            TimeSpan january = zone.GetUtcOffset(new DateTime(year, 1, 15, 12, 0, 0, DateTimeKind.Utc)), july = zone.GetUtcOffset(new DateTime(year, 7, 15, 12, 0, 0, DateTimeKind.Utc));
            return zone.BaseUtcOffset == standard && (january > july ? january : july) == (daylight ?? standard);
        }

        TimeZoneInfo[] candidates = [TimeZoneInfo.Local, .. Preferred.Select(CalendarItem.GetTimeZone), .. TimeZoneInfo.GetSystemTimeZones()];
        return Array.Find(candidates, IsSame)?.Id;
    }
}
