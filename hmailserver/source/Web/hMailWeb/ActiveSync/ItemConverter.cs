// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Xml.Linq;
using hMailServer.Web.Items;

namespace hMailServer.Web.ActiveSync;

/// <summary>Events and contacts as they are described in MS-ASCAL and MS-ASCNTC.</summary>
public static class ItemConverter
{
    private static readonly XNamespace Cal = "Calendar", Con = "Contacts", Base = "AirSyncBase";

    private const string CompactFormat = "yyyyMMdd'T'HHmmss'Z'";

    private static string Format(DateTime utc) => utc.ToString(CompactFormat, CultureInfo.InvariantCulture);

    public static DateTime? ReadTime(string? text)
    {
        if (text != null && DateTime.TryParseExact(text, [CompactFormat, "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", "yyyy-MM-dd'T'HH:mm:ss'Z'"], CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime value))
            return value;
        return null;
    }

    public static XElement CreateBody(string text, int type, int? limit)
    {
        int size = Encoding.UTF8.GetByteCount(text);
        bool truncated = limit is int max && text.Length > max;
        if (truncated)
        {
            int length = limit!.Value;
            // Half of a character outside of the basic plane is not valid text.
            if (length > 0 && char.IsHighSurrogate(text[length - 1]))
                length--;
            text = text[..length];
        }

        return new XElement(Base + "Body",
            new XElement(Base + "Type", type),
            new XElement(Base + "EstimatedDataSize", size),
            truncated ? new XElement(Base + "Truncated", 1) : null,
            text.Length > 0 ? new XElement(Base + "Data", text) : null);
    }

    public static XElement[] Write(EventData data, string user)
    {
        string zone = data.AllDay ? "UTC" : data.TimeZone;
        string Utc(DateTime local) => Format(data.AllDay ? local : CalendarItem.ToUtc(local, zone));
        bool organizer = data.Organizer?.Email.Equals(user, StringComparison.OrdinalIgnoreCase) != false;

        var elements = new List<XElement>
        {
            new(Cal + "TimeZone", TimeZoneBlob.Create(CalendarItem.GetTimeZone(zone), data.Start.Year)),
            new(Cal + "DtStamp", Format(DateTime.UtcNow)),
            new(Cal + "StartTime", Utc(data.Start)),
            new(Cal + "EndTime", Utc(data.End)),
            new(Cal + "Subject", data.Title),
            new(Cal + "UID", data.Uid),
            new(Cal + "AllDayEvent", data.AllDay ? 1 : 0),
            new(Cal + "BusyStatus", data.Free ? 0 : 2),
            new(Cal + "Sensitivity", data.Private ? 2 : 0),
            // 1 = meeting, 2 = received from someone else, 4 = cancelled.
            new(Cal + "MeetingStatus", (data.Guests.Length > 0 ? 1 : 0) | (data.Guests.Length > 0 && !organizer ? 2 : 0) | (data.Cancelled ? 4 : 0))
        };

        if (data.Location.Length > 0)
            elements.Add(new XElement(Cal + "Location", data.Location));
        if (data.Reminder is int reminder)
            elements.Add(new XElement(Cal + "Reminder", reminder));
        if (data.Description.Length > 0)
            elements.Add(CreateBody(data.Description, 1, null));

        if (data.Organizer != null)
        {
            elements.Add(new XElement(Cal + "OrganizerName", data.Organizer.Name.Length > 0 ? data.Organizer.Name : data.Organizer.Email));
            elements.Add(new XElement(Cal + "OrganizerEmail", data.Organizer.Email));
        }

        if (data.Guests.Length > 0)
        {
            elements.Add(new XElement(Cal + "Attendees", data.Guests.Select(guest => new XElement(Cal + "Attendee",
                new XElement(Cal + "Email", guest.Email),
                new XElement(Cal + "Name", guest.Name.Length > 0 ? guest.Name : guest.Email),
                new XElement(Cal + "AttendeeStatus", guest.Status switch { "tentative" => 2, "accepted" => 3, "declined" => 4, _ => 0 }),
                new XElement(Cal + "AttendeeType", 1)))));
        }

        if (data.Recurrence != null)
        {
            elements.Add(WriteRecurrence(data.Recurrence, data));

            if (data.Changes.Length > 0)
            {
                elements.Add(new XElement(Cal + "Exceptions", data.Changes.Select(change => change.Deleted
                    ? new XElement(Cal + "Exception", new XElement(Cal + "Deleted", 1), new XElement(Cal + "ExceptionStartTime", Utc(change.Original)))
                    : new XElement(Cal + "Exception",
                        new XElement(Cal + "ExceptionStartTime", Utc(change.Original)),
                        new XElement(Cal + "Subject", change.Title ?? data.Title),
                        new XElement(Cal + "StartTime", Utc(change.Start ?? change.Original)),
                        new XElement(Cal + "EndTime", Utc(change.End ?? (change.Start ?? change.Original) + (data.End - data.Start))),
                        string.IsNullOrEmpty(change.Location ?? data.Location) ? null : new XElement(Cal + "Location", change.Location ?? data.Location)))));
            }
        }

        return [.. elements];
    }

    private static XElement WriteRecurrence(Recurrence rule, EventData data)
    {
        int? days = rule.Days?.Aggregate(0, (mask, day) => mask | 1 << day);
        int type = rule.Frequency switch
        {
            "daily" => 0,
            "weekly" => 1,
            "monthly" => days == null ? 2 : 3,
            _ => days == null ? 5 : 6
        };

        var element = new XElement(Cal + "Recurrence", new XElement(Cal + "Type", type), new XElement(Cal + "Interval", rule.Interval));

        if (type == 1)
            element.Add(new XElement(Cal + "DayOfWeek", days ?? 1 << (int)data.Start.DayOfWeek));
        if (type is 3 or 6)
        {
            element.Add(new XElement(Cal + "DayOfWeek", days!.Value));
            element.Add(new XElement(Cal + "WeekOfMonth", rule.Week is int week and > 0 ? Math.Min(week, 5) : 5));
        }
        if (type is 2 or 5)
            element.Add(new XElement(Cal + "DayOfMonth", rule.MonthDay is int day and > 0 ? day : data.Start.Day));
        if (type is 5 or 6)
            element.Add(new XElement(Cal + "MonthOfYear", rule.Month ?? data.Start.Month));

        if (rule.Until is DateTime until)
            element.Add(new XElement(Cal + "Until", Format(until.Kind == DateTimeKind.Utc || data.AllDay ? until : CalendarItem.ToUtc(until, data.TimeZone))));
        else if (rule.Count is int count)
            element.Add(new XElement(Cal + "Occurrences", count));

        return element;
    }

    /// <summary>
    /// What a device leaves out of a change has not been changed, so the event as it was is needed.
    /// </summary>
    public static EventData ReadEvent(XElement source, EventData? previous, string? description)
    {
        string? Get(string name) => source.Element(Cal + name)?.Value;
        int? Number(string name) => int.TryParse(Get(name), out int value) ? value : null;

        EventData data = previous ?? new EventData { Uid = Get("UID") ?? "" };
        bool allDay = Number("AllDayEvent") is int flag ? flag == 1 : data.AllDay;

        // A device which changes another property may leave out the time zone.
        string zone = Get("TimeZone") is { Length: > 0 } blob ? TimeZoneBlob.Find(blob, data.TimeZone, ReadTime(Get("StartTime"))?.Year ?? DateTime.UtcNow.Year) : data.TimeZone;

        DateTime Local(DateTime utc)
        {
            DateTime local = TimeZoneInfo.ConvertTimeFromUtc(utc, CalendarItem.GetTimeZone(zone));
            return DateTime.SpecifyKind(allDay ? local.AddHours(12).Date : local, DateTimeKind.Unspecified);
        }

        DateTime start = ReadTime(Get("StartTime")) is DateTime newStart ? Local(newStart) : data.Start;
        DateTime end = ReadTime(Get("EndTime")) is DateTime newEnd ? Local(newEnd) : data.End;
        if (allDay && end <= start)
            end = start.AddDays(1);

        data = data with
        {
            Title = Get("Subject") ?? data.Title,
            Location = Get("Location") ?? (previous == null ? "" : data.Location),
            Description = description ?? data.Description,
            AllDay = allDay,
            TimeZone = allDay ? "UTC" : zone,
            Start = start,
            End = end,
            Free = Number("BusyStatus") is int busy ? busy == 0 : data.Free,
            Private = Number("Sensitivity") is int sensitivity ? sensitivity >= 2 : data.Private,
            Reminder = source.Element(Cal + "Reminder") is { } reminder ? (int.TryParse(reminder.Value, out int minutes) ? minutes : null) : data.Reminder
        };

        if (source.Element(Cal + "Attendees") is { } attendees)
        {
            data = data with
            {
                Guests = [.. attendees.Elements(Cal + "Attendee").Select(item =>
                {
                    string email = item.Element(Cal + "Email")?.Value ?? "";
                    string status = data.Guests.FirstOrDefault(guest => guest.Email.Equals(email, StringComparison.OrdinalIgnoreCase))?.Status ?? "needs-action";
                    return new Guest(item.Element(Cal + "Name")?.Value ?? "", email, status);
                }).Where(guest => guest.Email.Contains('@'))]
            };
        }

        if (source.Element(Cal + "Recurrence") is { } recurrence)
            data = data with { Recurrence = ReadRecurrence(recurrence, start, utc => Local(utc)) };
        else if (previous == null)
            data = data with { Recurrence = null };

        if (source.Element(Cal + "Exceptions") is { } exceptions)
        {
            var changes = new List<EventChange>();
            foreach (XElement item in exceptions.Elements(Cal + "Exception"))
            {
                if (ReadTime(item.Element(Cal + "ExceptionStartTime")?.Value) is not DateTime original)
                    continue;

                DateTime? changedStart = ReadTime(item.Element(Cal + "StartTime")?.Value), changedEnd = ReadTime(item.Element(Cal + "EndTime")?.Value);
                changes.Add(new EventChange(Local(original), item.Element(Cal + "Deleted")?.Value == "1", item.Element(Cal + "Subject")?.Value, item.Element(Cal + "Location")?.Value,
                    changedStart is DateTime a ? Local(a) : null, changedEnd is DateTime b ? Local(b) : null));
            }
            data = data with { Changes = [.. changes] };
        }

        return data;
    }

    private static Recurrence? ReadRecurrence(XElement source, DateTime start, Func<DateTime, DateTime> toLocal)
    {
        int? Number(string name) => int.TryParse(source.Element(Cal + name)?.Value, out int value) ? value : null;

        int type = Number("Type") ?? -1;
        int[]? days = Number("DayOfWeek") is int mask ? [.. Enumerable.Range(0, 7).Where(day => (mask & 1 << day) != 0)] : null;
        int? week = Number("WeekOfMonth") is int value ? (value == 5 ? -1 : value) : null;
        int interval = Math.Clamp(Number("Interval") ?? 1, 1, 999);
        DateTime? until = ReadTime(source.Element(Cal + "Until")?.Value) is DateTime end ? toLocal(end) : null;
        int? count = Number("Occurrences");

        // Every weekday is a daily event with days for some devices.
        return type switch
        {
            0 when days is { Length: > 0 and < 7 } => new Recurrence("weekly", interval, days, null, null, null, until, count),
            0 => new Recurrence("daily", interval, null, null, null, null, until, count),
            1 => new Recurrence("weekly", interval, days ?? [(int)start.DayOfWeek], null, null, null, until, count),
            2 => new Recurrence("monthly", interval, null, Number("DayOfMonth") ?? start.Day, null, null, until, count),
            3 => new Recurrence("monthly", interval, days ?? [(int)start.DayOfWeek], null, week ?? 1, null, until, count),
            5 => new Recurrence("yearly", interval, null, Number("DayOfMonth") ?? start.Day, null, Number("MonthOfYear") ?? start.Month, until, count),
            6 => new Recurrence("yearly", interval, days ?? [(int)start.DayOfWeek], null, week ?? 1, Number("MonthOfYear") ?? start.Month, until, count),
            _ => null
        };
    }

    private static readonly (string Name, Func<ContactData, string> Get, Func<ContactData, string, ContactData> Set)[] ContactFields =
    [
        ("FirstName", contact => contact.FirstName, (contact, value) => contact with { FirstName = value }),
        ("LastName", contact => contact.LastName, (contact, value) => contact with { LastName = value }),
        ("CompanyName", contact => contact.Company, (contact, value) => contact with { Company = value }),
        ("JobTitle", contact => contact.JobTitle, (contact, value) => contact with { JobTitle = value }),
        ("MobilePhoneNumber", contact => contact.Mobile, (contact, value) => contact with { Mobile = value }),
        ("BusinessPhoneNumber", contact => contact.WorkPhone, (contact, value) => contact with { WorkPhone = value }),
        ("HomePhoneNumber", contact => contact.HomePhone, (contact, value) => contact with { HomePhone = value }),
        ("BusinessAddressStreet", contact => contact.Street, (contact, value) => contact with { Street = value }),
        ("BusinessAddressCity", contact => contact.City, (contact, value) => contact with { City = value }),
        ("BusinessAddressPostalCode", contact => contact.PostalCode, (contact, value) => contact with { PostalCode = value }),
        ("BusinessAddressCountry", contact => contact.Country, (contact, value) => contact with { Country = value })
    ];

    public static XElement[] Write(ContactData contact)
    {
        List<XElement> elements = [.. ContactFields.Where(field => field.Get(contact).Length > 0).Select(field => new XElement(Con + field.Name, field.Get(contact)))];
        elements.Add(new XElement(Con + "FileAs", contact.DisplayName));

        for (int i = 0; i < Math.Min(3, contact.Emails.Length); i++)
            elements.Add(new XElement(Con + $"Email{i + 1}Address", contact.Emails[i]));

        if (contact.Note.Length > 0)
            elements.Add(CreateBody(contact.Note, 1, null));

        return [.. elements];
    }

    public static ContactData ReadContact(XElement source, ContactData? previous, string? note)
    {
        ContactData contact = previous ?? new ContactData();

        foreach ((string name, _, Func<ContactData, string, ContactData> set) in ContactFields)
        {
            if (source.Element(Con + name) is { } element)
                contact = set(contact, element.Value);
        }

        // More than three addresses can only be entered in the browser, and are kept.
        string[] emails = [.. contact.Emails, .. Enumerable.Repeat("", Math.Max(0, 3 - contact.Emails.Length))];
        for (int i = 0; i < 3; i++)
        {
            if (source.Element(Con + $"Email{i + 1}Address")?.Value is string value)
                emails[i] = MimeKit.MailboxAddress.TryParse(value, out MimeKit.MailboxAddress? mailbox) ? mailbox.Address : value;
        }

        return contact with { Emails = [.. emails.Where(email => email.Length > 0)], Note = note ?? contact.Note };
    }
}

/// <summary>A time zone as the Windows structure TIME_ZONE_INFORMATION, in base64.</summary>
public static class TimeZoneBlob
{
    private const int Size = 172;

    public static string Create(TimeZoneInfo zone, int year)
    {
        var data = new byte[Size];
        (int bias, byte[] standard, byte[] daylight, int daylightBias) = Describe(zone, year);

        BinaryPrimitives.WriteInt32LittleEndian(data, bias);
        WriteName(data.AsSpan(4, 64), zone.StandardName);
        standard.CopyTo(data, 68);
        WriteName(data.AsSpan(88, 64), zone.DaylightName);
        daylight.CopyTo(data, 152);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(168), daylightBias);

        return Convert.ToBase64String(data);
    }

    private static void WriteName(Span<byte> target, string name) => Encoding.Unicode.GetBytes(name.AsSpan(0, Math.Min(name.Length, 31)), target);

    private static (int Bias, byte[] Standard, byte[] Daylight, int DaylightBias) Describe(TimeZoneInfo zone, int year)
    {
        int bias = -(int)zone.BaseUtcOffset.TotalMinutes;
        var none = new byte[16];
        var date = new DateTime(Math.Clamp(year, 1900, 2200), 7, 1);

        TimeZoneInfo.AdjustmentRule? rule = Array.Find(zone.GetAdjustmentRules(), item => item.DateStart <= date && item.DateEnd >= date);
        if (rule == null || rule.DaylightDelta == TimeSpan.Zero)
            return (bias - (int)(rule?.BaseUtcOffsetDelta.TotalMinutes ?? 0), none, none, 0);

        return (bias, WriteDate(rule.DaylightTransitionEnd, date.Year), WriteDate(rule.DaylightTransitionStart, date.Year), -(int)rule.DaylightDelta.TotalMinutes);
    }

    /// <summary>SYSTEMTIME: year, month, day of the week, which of them in the month, and the time.</summary>
    private static byte[] WriteDate(TimeZoneInfo.TransitionTime transition, int year)
    {
        int week = transition.Week;
        DayOfWeek day = transition.DayOfWeek;

        if (transition.IsFixedDateRule)
        {
            // The rules of the IANA database are stored with the date of one year.
            var date = new DateTime(year, transition.Month, Math.Min(transition.Day, DateTime.DaysInMonth(year, transition.Month)));
            day = date.DayOfWeek;
            week = date.Day + 7 > DateTime.DaysInMonth(year, transition.Month) ? 5 : (date.Day - 1) / 7 + 1;
        }

        var data = new byte[16];
        short[] values = [0, (short)transition.Month, (short)day, (short)week, (short)transition.TimeOfDay.Hour, (short)transition.TimeOfDay.Minute, 0, 0];
        for (int i = 0; i < values.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(i * 2), values[i]);
        return data;
    }

    /// <summary>Devices only send the rules, which several zones have in common. The result is an IANA name.</summary>
    public static string Find(string text, string preferred, int year)
    {
        byte[] data;
        try
        {
            data = Convert.FromBase64String(text);
        }
        catch (FormatException)
        {
            return preferred;
        }

        if (data.Length != Size)
            return preferred;

        int bias = BinaryPrimitives.ReadInt32LittleEndian(data);
        byte[] standard = data[68..84], daylight = data[152..168];

        bool Matches(TimeZoneInfo zone)
        {
            var rules = Describe(zone, year);
            return rules.Bias == bias && rules.Standard.AsSpan(2, 6).SequenceEqual(standard.AsSpan(2, 6)) && rules.Daylight.AsSpan(2, 6).SequenceEqual(daylight.AsSpan(2, 6));
        }

        if (Matches(CalendarItem.GetTimeZone(preferred)))
            return preferred;
        if (Matches(TimeZoneInfo.Local))
            return ToIana(TimeZoneInfo.Local);

        TimeZoneInfo? found = TimeZoneInfo.GetSystemTimeZones().FirstOrDefault(Matches);
        return found == null ? "UTC" : ToIana(found);
    }

    private static string ToIana(TimeZoneInfo zone) => zone.HasIanaId ? zone.Id : TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out string? name) ? name : "UTC";
}
