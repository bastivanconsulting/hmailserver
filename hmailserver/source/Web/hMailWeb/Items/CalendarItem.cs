// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Net;
using hMailServer.Web.Mail;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using MimeKit;

namespace hMailServer.Web.Items;

/// <summary>Frequency is daily, weekly, monthly or yearly. Days are 0 for Sunday to 6.</summary>
public sealed record Recurrence(string Frequency, int Interval, int[]? Days, int? MonthDay, int? Week, int? Month, DateTime? Until, int? Count);

/// <summary>An occurrence which differs from the others. Start is when it would otherwise have been.</summary>
public sealed record EventChange(DateTime Original, bool Deleted, string? Title = null, string? Location = null, DateTime? Start = null, DateTime? End = null);

/// <summary>Status is needs-action, accepted, declined or tentative.</summary>
public sealed record Guest(string Name, string Email, string Status);

/// <summary>The times are local times in the time zone. The end of an event is not a part of it.</summary>
public sealed record EventData
{
    public string Uid { get; init; } = "";
    public string Title { get; init; } = "";
    public string Location { get; init; } = "";
    public string Description { get; init; } = "";
    public DateTime Start { get; init; }
    public DateTime End { get; init; }
    public bool AllDay { get; init; }
    public string TimeZone { get; init; } = "UTC";
    public Recurrence? Recurrence { get; init; }
    public EventChange[] Changes { get; init; } = [];
    public Guest? Organizer { get; init; }
    public Guest[] Guests { get; init; } = [];
    public int? Reminder { get; init; }
    public bool Free { get; init; }
    public bool Private { get; init; }
    public bool Cancelled { get; init; }
    public int Sequence { get; init; }

    /// <summary>Set if a message is only about this occurrence of an event which repeats.</summary>
    public DateTime? Occurrence { get; init; }
}

/// <summary>Start and End are UTC, or dates for events which last all day.</summary>
public sealed record Occurrence(string Id, string Title, string Location, DateTime Start, DateTime End, DateTime Original, bool AllDay, bool Repeats, bool Free, string Status);

/// <summary>A message which invites to an event, changes or cancels it, or answers an invitation.</summary>
public sealed record Invitation(string Method, EventData Event, string MyStatus, string Content);

public static class CalendarItem
{
    private const int MaxOccurrences = 1000;

    public static EventData? Parse(string content)
    {
        try
        {
            return Read(Ical.Net.Calendar.Load(TimeZoneNames.Replace(content)));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Anyone can send a calendar, and the library throws all kinds of exceptions, also when
            // the values are read. The message itself must still be shown and synchronized.
            return null;
        }
    }

    private static EventData? Read(Ical.Net.Calendar? calendar)
    {
        CalendarEvent? main = calendar?.Events.FirstOrDefault(item => item.RecurrenceIdentifier == null) ?? calendar?.Events.FirstOrDefault();
        if (main?.Start == null)
            return null;

        bool allDay = main.IsAllDay;
        string zone = allDay || main.Start.IsFloating ? "UTC" : main.Start.TzId ?? "UTC";
        if (!IsTimeZone(zone))
            zone = "UTC";

        DateTime Local(CalDateTime value) => allDay || value.IsFloating || value.TzId == zone ? value.Value : TimeZoneInfo.ConvertTimeFromUtc(value.AsUtc, GetTimeZone(zone));

        DateTime start = Local(main.Start);
        DateTime end = main.End != null ? Local(main.End) : main.Duration != null ? start + main.Duration.Value.ToTimeSpanUnspecified() : allDay ? start.AddDays(1) : start;
        if (end < start)
            end = start;

        var changes = new List<EventChange>();
        foreach (CalDateTime excluded in main.ExceptionDates.GetAllDates())
            changes.Add(new EventChange(Local(excluded), true));

        foreach (CalendarEvent item in calendar!.Events)
        {
            if (item == main || item.Uid != main.Uid || item.RecurrenceIdentifier?.StartTime is not { } original || item.Start == null)
                continue;

            changes.Add(new EventChange(Local(original), item.Status == "CANCELLED", item.Summary, item.Location, Local(item.Start), item.End != null ? Local(item.End) : null));
        }

        Alarm? alarm = main.Alarms.FirstOrDefault(item => item.Trigger is { IsRelative: true, Duration: not null });

        return new EventData
        {
            Uid = main.Uid ?? Guid.NewGuid().ToString(),
            Title = main.Summary ?? "",
            Location = main.Location ?? "",
            Description = main.Description ?? "",
            Start = start,
            End = end,
            AllDay = allDay,
            TimeZone = zone,
            Recurrence = ReadRecurrence(main.RecurrenceRule, start, Local),
            Changes = [.. changes],
            Organizer = main.Organizer?.Value == null ? null : new Guest(main.Organizer.CommonName ?? "", GetEmail(main.Organizer.Value), "accepted"),
            Guests = [.. main.Attendees.Where(guest => guest.Value != null).Select(guest => new Guest(guest.CommonName ?? "", GetEmail(guest.Value!), (guest.ParticipationStatus ?? "needs-action").ToLowerInvariant()))],
            Reminder = alarm == null ? null : (int)Math.Max(0, -alarm.Trigger!.Duration!.Value.ToTimeSpanUnspecified().TotalMinutes),
            Free = main.Transparency == "TRANSPARENT",
            Private = main.Class is "PRIVATE" or "CONFIDENTIAL",
            Cancelled = main.Status == "CANCELLED",
            Sequence = main.Sequence,
            Occurrence = main.RecurrenceIdentifier?.StartTime is { } occurrence ? Local(occurrence) : null
        };
    }

    private static string GetEmail(Uri value) => value.OriginalString.Replace("mailto:", "", StringComparison.OrdinalIgnoreCase).Trim();

    public static bool IsTimeZone(string zone) => zone is "UTC" || TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _);

    public static TimeZoneInfo GetTimeZone(string zone) => TimeZoneInfo.TryFindSystemTimeZoneById(zone, out TimeZoneInfo? found) ? found : TimeZoneInfo.Utc;

    /// <summary>A time which does not exist, because the clocks are changed, is moved forward.</summary>
    public static DateTime ToUtc(DateTime local, string zone)
    {
        TimeZoneInfo info = GetTimeZone(zone);
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(info.IsInvalidTime(local) ? local.AddHours(1) : local, info);
    }

    private static Recurrence? ReadRecurrence(RecurrenceRule? rule, DateTime start, Func<CalDateTime, DateTime> local)
    {
        // Events which repeat within a day are not supported, and could be used to overload the server.
        string? frequency = rule?.Frequency switch
        {
            FrequencyType.Daily => "daily",
            FrequencyType.Weekly => "weekly",
            FrequencyType.Monthly => "monthly",
            FrequencyType.Yearly => "yearly",
            _ => null
        };

        if (frequency == null)
            return null;

        int[]? days = rule!.ByDay.Count > 0 ? [.. rule.ByDay.Select(day => (int)day.DayOfWeek).Distinct()] : null;
        int? week = frequency is "monthly" or "yearly" && days != null ? rule.ByDay[0].Offset ?? (rule.BySetPosition.Count > 0 ? rule.BySetPosition[0] : null) : null;

        // Written in UTC. A date includes the whole day.
        DateTime? until = rule.Until == null ? null : rule.Until.HasTime ? local(rule.Until) : rule.Until.Value.Date.AddDays(1).AddSeconds(-1);

        return new Recurrence(frequency, Math.Max(1, rule.Interval), days, rule.ByMonthDay.Count > 0 ? rule.ByMonthDay[0] : null, week,
            frequency == "yearly" ? (rule.ByMonth.Count > 0 ? rule.ByMonth[0] : start.Month) : null, until, rule.Count);
    }

    private static RecurrenceRule WriteRecurrence(Recurrence recurrence, EventData data)
    {
        var rule = new RecurrenceRule(recurrence.Frequency switch
        {
            "daily" => FrequencyType.Daily,
            "weekly" => FrequencyType.Weekly,
            "monthly" => FrequencyType.Monthly,
            "yearly" => FrequencyType.Yearly,
            _ => throw new UserException(HttpStatusCode.BadRequest, "badEvent")
        }, Math.Clamp(recurrence.Interval, 1, 999));

        foreach (int day in recurrence.Days ?? [])
        {
            if (day is < 0 or > 6)
                throw new UserException(HttpStatusCode.BadRequest, "badEvent");
            rule.ByDay.Add(recurrence.Week is int week ? new WeekDay((DayOfWeek)day, week) : new WeekDay((DayOfWeek)day));
        }

        if (recurrence is { MonthDay: int monthDay, Days: null })
            rule.ByMonthDay.Add(monthDay);
        if (recurrence is { Month: int month, Frequency: "yearly" })
            rule.ByMonth.Add(month);

        // RFC 5545: the same kind of value as the start of the event, or UTC if that has a time zone.
        if (recurrence.Until is DateTime until)
            rule.Until = data.AllDay ? new CalDateTime(DateOnly.FromDateTime(until)) : new CalDateTime(ToUtc(until, data.TimeZone), "UTC", true);
        else if (recurrence.Count is > 0 and int count)
            rule.Count = Math.Min(count, MaxOccurrences);

        return rule;
    }

    private static CalDateTime Write(DateTime value, EventData data) =>
        data.AllDay ? new CalDateTime(DateOnly.FromDateTime(value)) : new CalDateTime(DateTime.SpecifyKind(value, DateTimeKind.Unspecified), data.TimeZone, true);

    private static Ical.Net.Calendar Create(EventData data, string? method = null)
    {
        var calendar = new Ical.Net.Calendar { ProductId = "-//Bastivan Consulting SAS//hMail V2//EN", Method = method };
        if (!data.AllDay && data.TimeZone != "UTC")
            calendar.AddTimeZone(data.TimeZone);

        CalendarEvent main = CreateEvent(data, data.Start, data.End, data.Title, data.Location);
        if (data.Recurrence != null)
            main.RecurrenceRule = WriteRecurrence(data.Recurrence, data);

        if (data.Occurrence is DateTime occurrence)
            main.RecurrenceIdentifier = new RecurrenceIdentifier(Write(occurrence, data));

        calendar.Events.Add(main);

        foreach (EventChange change in data.Changes.Where(_ => data.Recurrence != null))
        {
            if (change.Deleted)
            {
                main.ExceptionDates.Add(Write(change.Original, data));
                continue;
            }

            DateTime start = change.Start ?? change.Original;
            CalendarEvent item = CreateEvent(data, start, change.End ?? start + (data.End - data.Start), change.Title ?? data.Title, change.Location ?? data.Location);
            item.RecurrenceIdentifier = new RecurrenceIdentifier(Write(change.Original, data));
            calendar.Events.Add(item);
        }

        return calendar;
    }

    private static CalendarEvent CreateEvent(EventData data, DateTime start, DateTime end, string title, string location)
    {
        var item = new CalendarEvent
        {
            Uid = data.Uid,
            Summary = title,
            Location = location.Length > 0 ? location : null,
            Description = data.Description.Length > 0 ? data.Description : null,
            Start = Write(start, data),
            End = Write(end, data),
            DtStamp = new CalDateTime(DateTime.UtcNow, "UTC", true),
            Sequence = data.Sequence,
            Transparency = data.Free ? "TRANSPARENT" : "OPAQUE",
            Class = data.Private ? "PRIVATE" : "PUBLIC",
            Status = data.Cancelled ? "CANCELLED" : "CONFIRMED"
        };

        if (data.Organizer != null && data.Guests.Length > 0)
            item.Organizer = new Organizer("mailto:" + data.Organizer.Email) { CommonName = data.Organizer.Name };

        foreach (Guest guest in data.Guests)
        {
            item.Attendees.Add(new Attendee("mailto:" + guest.Email)
            {
                CommonName = guest.Name.Length > 0 ? guest.Name : guest.Email,
                ParticipationStatus = guest.Status.ToUpperInvariant(),
                Role = "REQ-PARTICIPANT",
                Rsvp = guest.Status == "needs-action"
            });
        }

        if (data.Reminder is int minutes)
            item.Alarms.Add(new Alarm { Action = "DISPLAY", Description = title, Trigger = new Trigger(Ical.Net.DataTypes.Duration.FromMinutes(-minutes)) });

        return item;
    }

    public static string Write(EventData data, string? method = null) => new CalendarSerializer().SerializeToString(Create(data, method)) ?? "";

    /// <summary>
    /// Whether an event can be stored. Invitations come from anyone, and an event which can't be
    /// calculated would otherwise be in the calendar without being shown.
    /// </summary>
    public static bool IsValid(EventData data)
    {
        if (data.End < data.Start || data.Start.Year is < 1970 or > 2200 || data.End - data.Start > TimeSpan.FromDays(370) || !IsTimeZone(data.TimeZone) ||
            data.Title.Length > 1000 || data.Location.Length > 1000 || data.Description.Length > 100_000 || data.Guests.Length > 200 || data.Changes.Length > 1000)
            return false;

        try
        {
            DateTime from = DateTime.SpecifyKind(data.Start, DateTimeKind.Utc).AddDays(-1);
            foreach (Occurrence _ in Expand("", data, from, from.AddDays(400), ""))
            {
            }
            return Parse(Write(data)) != null;
        }
        catch (Exception error) when (error is not (OutOfMemoryException or UserException))
        {
            return false;
        }
    }

    /// <summary>The occurrences between two times in UTC.</summary>
    public static IEnumerable<Occurrence> Expand(string id, EventData data, DateTime from, DateTime to, string user)
    {
        if (data.Cancelled)
            yield break;

        string status = data.Guests.FirstOrDefault(guest => guest.Email.Equals(user, StringComparison.OrdinalIgnoreCase))?.Status ?? "";
        TimeSpan duration = data.End - data.Start;

        foreach ((DateTime original, DateTime start, DateTime end, EventChange? change) in GetTimes(data, from - duration - TimeSpan.FromDays(1), to))
        {
            DateTime utcStart = data.AllDay ? DateTime.SpecifyKind(start, DateTimeKind.Utc) : ToUtc(start, data.TimeZone);
            DateTime utcEnd = data.AllDay ? DateTime.SpecifyKind(end, DateTimeKind.Utc) : ToUtc(end, data.TimeZone);

            if (utcStart < to && (utcEnd > from || (utcEnd == utcStart && utcStart >= from)))
                yield return new Occurrence(id, change?.Title ?? data.Title, change?.Location ?? data.Location, utcStart, utcEnd, original, data.AllDay, data.Recurrence != null, data.Free, status);
        }
    }

    private static IEnumerable<(DateTime Original, DateTime Start, DateTime End, EventChange? Change)> GetTimes(EventData data, DateTime from, DateTime to)
    {
        TimeSpan duration = data.End - data.Start;

        if (data.Recurrence == null)
        {
            yield return (data.Start, data.Start, data.End, null);
            yield break;
        }

        var changes = new Dictionary<DateTime, EventChange>();
        foreach (EventChange change in data.Changes)
            changes[change.Original] = change;

        foreach (EventChange change in changes.Values.Where(change => !change.Deleted))
        {
            DateTime start = change.Start ?? change.Original;
            yield return (change.Original, start, change.End ?? start + duration, change);
        }

        // The changes are applied here, so the library only has to know the rule.
        CalendarEvent rule = Create(data with { Changes = [] }).Events[0]!;
        CalDateTime first = Write(from < data.Start ? data.Start : from, data);

        foreach (DateTime start in rule.GetOccurrences(first, null).Take(MaxOccurrences).Select(item => item.Period.StartTime.Value))
        {
            if (start > to.AddDays(1))
                yield break;

            if (!changes.ContainsKey(start))
                yield return (start, start, start + duration, null);
        }
    }

    public static Invitation? ReadInvitation(string content, string user)
    {
        EventData? data = Parse(content);
        if (data == null)
            return null;

        string method = "REQUEST";
        foreach (string line in content.Split('\n'))
        {
            if (line.StartsWith("METHOD:", StringComparison.OrdinalIgnoreCase))
                method = line[7..].Trim().ToUpperInvariant();
        }

        Guest? me = data.Guests.FirstOrDefault(guest => guest.Email.Equals(user, StringComparison.OrdinalIgnoreCase));
        return new Invitation(method, data, me?.Status ?? "", content);
    }

    /// <summary>The message which invites the guests, or which tells them that the event is cancelled.</summary>
    public static MimeMessage CreateInvitation(MailSession session, EventData data, IEnumerable<Guest> guests, bool cancel)
    {
        string method = cancel ? "CANCEL" : "REQUEST";
        return CreateMessage(session, guests, (cancel ? "Annulé : " : "") + data.Title, data, method);
    }

    public static MimeMessage CreateAnswer(MailSession session, EventData data, string status)
    {
        Guest me = data.Guests.FirstOrDefault(guest => guest.Email.Equals(session.User, StringComparison.OrdinalIgnoreCase)) ?? new Guest("", session.User, "");
        string prefix = status switch { "accepted" => "Accepté : ", "declined" => "Refusé : ", _ => "Provisoire : " };

        // RFC 5546: an answer only contains the guest who sends it.
        return CreateMessage(session, [data.Organizer!], prefix + data.Title, data with { Guests = [me with { Status = status }], Reminder = null }, "REPLY");
    }

    private static MimeMessage CreateMessage(MailSession session, IEnumerable<Guest> to, string subject, EventData data, string method)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("", session.User));
        foreach (Guest guest in to)
            message.To.Add(new MailboxAddress(guest.Name, guest.Email));
        message.Subject = subject.ReplaceLineEndings(" ");

        string when = data.AllDay ? data.Start.ToString("dd/MM/yyyy") : data.Start.ToString("dd/MM/yyyy HH:mm") + " (" + data.TimeZone + ")";
        var calendar = new TextPart("calendar") { Text = Write(data, method) };
        calendar.ContentType.Parameters.Add("method", method);

        message.Body = new MultipartAlternative
        {
            new TextPart("plain") { Text = data.Title + "\n" + when + (data.Location.Length > 0 ? "\n" + data.Location : "") + (data.Description.Length > 0 ? "\n\n" + data.Description : "") },
            calendar
        };

        return message;
    }
}
