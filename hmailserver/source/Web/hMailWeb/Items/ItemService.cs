// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Net;
using hMailServer.Web.Mail;

namespace hMailServer.Web.Items;

/// <summary>What the webmail and ActiveSync do with events and contacts.</summary>
public static class ItemService
{
    private const int MaxTextLength = 100_000;

    private static Occurrence[] Expand(StoredItem item, EventData data, DateTime from, DateTime to, string user)
    {
        try
        {
            return [.. CalendarItem.Expand(item.Id, data, from, to, user)];
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Another program may have written it. The rest of the calendar is still shown.
            return [];
        }
    }

    public static Task<List<(StoredItem Item, EventData Data)>> GetEventsAsync(MailSession session, CancellationToken cancel) =>
        session.UseAsync(async client => (await ItemStore.Calendar.LoadAsync(session, client, cancel))
            .Select(item => (Item: item, Data: CalendarItem.Parse(item.Content))).Where(pair => pair.Data != null).Select(pair => (pair.Item, pair.Data!)).ToList(), cancel);

    public static async Task<Occurrence[]> GetOccurrencesAsync(MailSession session, DateTime from, DateTime to, CancellationToken cancel)
    {
        if (to <= from || to - from > TimeSpan.FromDays(400))
            throw new UserException(HttpStatusCode.BadRequest, "badEvent");

        return [.. (await GetEventsAsync(session, cancel)).SelectMany(pair => Expand(pair.Item, pair.Data, from, to, session.User)).OrderBy(item => item.Start)];
    }

    public static async Task<EventData> GetEventAsync(MailSession session, string id, CancellationToken cancel)
    {
        StoredItem? item = await session.UseAsync(client => ItemStore.Calendar.FindAsync(session, client, id, cancel), cancel);
        return item == null ? throw new UserException(HttpStatusCode.NotFound, "eventNotFound") : CalendarItem.Parse(item.Content)!;
    }

    /// <summary>Saves an event and informs the guests, if the user is the organizer.</summary>
    public static async Task<StoredItem> SaveEventAsync(MailSession session, string? id, EventData data, bool notify, CancellationToken cancel)
    {
        data = data with { Occurrence = null };
        if (!CalendarItem.IsValid(data))
            throw new UserException(HttpStatusCode.BadRequest, "badEvent");

        if (data.Guests.Any(guest => !MimeKit.MailboxAddress.TryParse(guest.Email, out MimeKit.MailboxAddress? mailbox) || !mailbox.Address.Contains('@')))
            throw new UserException(HttpStatusCode.BadRequest, "badAddress");

        EventData? previous = id == null ? null : await GetEventAsync(session, id, cancel);

        data = data with
        {
            Uid = previous?.Uid ?? (data.Uid.Length > 0 ? data.Uid : Guid.NewGuid() + "@" + session.Domain),
            Organizer = previous?.Organizer ?? data.Organizer ?? (data.Guests.Length > 0 ? new Guest("", session.User, "accepted") : null),
            Sequence = previous == null ? data.Sequence : previous.Sequence + 1
        };

        StoredItem item = await session.UseAsync(client => ItemStore.Calendar.SaveAsync(session, client, ItemStore.CreateId(data.Uid), data.Title, CalendarItem.Write(data), cancel), cancel);

        if (notify && IsOrganizer(session, data))
        {
            Guest[] removed = [.. (previous?.Guests ?? []).Where(guest => !data.Guests.Any(other => other.Email.Equals(guest.Email, StringComparison.OrdinalIgnoreCase)))];
            if (removed.Length > 0)
                await Mailbox.SendAsync(session, CalendarItem.CreateInvitation(session, data with { Guests = removed, Cancelled = true }, removed, true), cancel);
            if (data.Guests.Length > 0)
                await Mailbox.SendAsync(session, CalendarItem.CreateInvitation(session, data, data.Guests, false), cancel);
        }

        return item;
    }

    private static bool IsOrganizer(MailSession session, EventData data) => data.Organizer?.Email.Equals(session.User, StringComparison.OrdinalIgnoreCase) == true;

    public static async Task DeleteEventAsync(MailSession session, string id, DateTime? occurrence, bool notify, CancellationToken cancel)
    {
        EventData data = await GetEventAsync(session, id, cancel);

        if (occurrence is DateTime original && data.Recurrence != null)
        {
            EventChange[] changes = [.. data.Changes.Where(change => change.Original != original), new EventChange(original, true)];
            await SaveEventAsync(session, id, data with { Changes = changes }, notify, cancel);
            return;
        }

        await session.UseAsync(client => ItemStore.Calendar.DeleteAsync(session, client, id, cancel), cancel);

        if (notify && data.Guests.Length > 0 && IsOrganizer(session, data))
            await Mailbox.SendAsync(session, CalendarItem.CreateInvitation(session, data with { Cancelled = true, Sequence = data.Sequence + 1 }, data.Guests, true), cancel);
    }

    /// <summary>
    /// Puts an event which the user was invited to in the calendar, and tells the organizer. Returns
    /// the identifier of the event.
    /// </summary>
    public static async Task<string> AnswerAsync(MailSession session, Invitation invitation, string status, bool notify, CancellationToken cancel)
    {
        EventData data = invitation.Event;
        string id = ItemStore.CreateId(data.Uid);

        if (invitation.Method == "REPLY")
        {
            // The guests are those of the whole series.
            if (data.Occurrence == null)
                await UpdateGuestAsync(session, id, data, cancel);
            return id;
        }

        bool cancelled = invitation.Method == "CANCEL";
        bool remove = cancelled || status == "declined";
        bool answer = notify && !cancelled && !IsOrganizer(session, data);

        if (!cancelled && (status is not ("accepted" or "declined" or "tentative") || data.Organizer == null))
            throw new UserException(HttpStatusCode.BadRequest, "badEvent");

        if (data.Occurrence is DateTime occurrence)
        {
            StoredItem? series = await session.UseAsync(client => ItemStore.Calendar.FindAsync(session, client, id, cancel), cancel);

            if (series != null && CalendarItem.Parse(series.Content) is { Recurrence: not null } stored)
            {
                await SaveOccurrenceAsync(session, id, stored, data, occurrence, remove, cancel);
                if (answer)
                    await Mailbox.SendAsync(session, CalendarItem.CreateAnswer(session, data, status), cancel);
                return id;
            }

            // The user was only invited to this one.
            id = ItemStore.CreateId(data.Uid + "\n" + occurrence.ToString("s"));
        }

        if (remove)
            await session.UseAsync(client => ItemStore.Calendar.DeleteAsync(session, client, id, cancel), cancel);
        else
        {
            Guest[] guests = [.. data.Guests.Select(guest => guest.Email.Equals(session.User, StringComparison.OrdinalIgnoreCase) ? guest with { Status = status } : guest)];
            EventData accepted = data with { Guests = guests, Reminder = 15, Occurrence = null };
            if (!CalendarItem.IsValid(accepted))
                throw new UserException(HttpStatusCode.BadRequest, "badEvent");

            await session.UseAsync(client => ItemStore.Calendar.SaveAsync(session, client, id, data.Title, CalendarItem.Write(accepted), cancel), cancel);
        }

        if (answer)
            await Mailbox.SendAsync(session, CalendarItem.CreateAnswer(session, data, status), cancel);
        return id;
    }

    /// <summary>Changes or removes one occurrence, and keeps the others.</summary>
    private static async Task SaveOccurrenceAsync(MailSession session, string id, EventData stored, EventData data, DateTime occurrence, bool remove, CancellationToken cancel)
    {
        DateTime Convert(DateTime time) => stored.AllDay || data.AllDay || stored.TimeZone == data.TimeZone ? time :
            TimeZoneInfo.ConvertTimeFromUtc(CalendarItem.ToUtc(time, data.TimeZone), CalendarItem.GetTimeZone(stored.TimeZone));

        DateTime original = Convert(occurrence);
        EventChange change = remove ? new EventChange(original, true) : new EventChange(original, false, data.Title, data.Location, Convert(data.Start), Convert(data.End));
        EventData changed = stored with { Changes = [.. stored.Changes.Where(other => other.Original != original), change] };

        if (!CalendarItem.IsValid(changed))
            throw new UserException(HttpStatusCode.BadRequest, "badEvent");

        await session.UseAsync(client => ItemStore.Calendar.SaveAsync(session, client, id, changed.Title, CalendarItem.Write(changed), cancel), cancel);
    }

    private static async Task UpdateGuestAsync(MailSession session, string id, EventData answer, CancellationToken cancel)
    {
        if (answer.Guests.Length != 1)
            return;

        EventData data = await GetEventAsync(session, id, cancel);
        Guest[] guests = [.. data.Guests.Select(guest => guest.Email.Equals(answer.Guests[0].Email, StringComparison.OrdinalIgnoreCase) ? guest with { Status = answer.Guests[0].Status } : guest)];
        await session.UseAsync(client => ItemStore.Calendar.SaveAsync(session, client, id, data.Title, CalendarItem.Write(data with { Guests = guests }), cancel), cancel);
    }

    public static Task<List<(StoredItem Item, ContactData Data)>> GetContactsAsync(MailSession session, CancellationToken cancel) =>
        session.UseAsync(async client => (await ItemStore.Contacts.LoadAsync(session, client, cancel)).Select(item => (item, ContactItem.Parse(item.Id, item.Content))).ToList(), cancel);

    public static Task<StoredItem> SaveContactAsync(MailSession session, ContactData contact, CancellationToken cancel)
    {
        string content = ContactItem.Write(contact);
        if (contact.DisplayName.Length == 0 || content.Length > MaxTextLength)
            throw new UserException(HttpStatusCode.BadRequest, "badContact");

        string id = contact.Id.Length > 0 ? contact.Id : Guid.NewGuid().ToString("N");
        if (id.Length > 64 || !id.All(char.IsAsciiLetterOrDigit))
            throw new UserException(HttpStatusCode.BadRequest, "badContact");

        return session.UseAsync(client => ItemStore.Contacts.SaveAsync(session, client, id, contact.DisplayName, content, cancel), cancel);
    }

    public static Task DeleteContactAsync(MailSession session, string id, CancellationToken cancel) =>
        session.UseAsync(client => ItemStore.Contacts.DeleteAsync(session, client, id, cancel), cancel);
}
