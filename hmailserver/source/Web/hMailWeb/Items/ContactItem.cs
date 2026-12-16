// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Text;

namespace hMailServer.Web.Items;

public sealed record ContactData
{
    public string Id { get; init; } = "";
    public string FirstName { get; init; } = "";
    public string LastName { get; init; } = "";
    public string Company { get; init; } = "";
    public string JobTitle { get; init; } = "";
    public string[] Emails { get; init; } = [];
    public string Mobile { get; init; } = "";
    public string WorkPhone { get; init; } = "";
    public string HomePhone { get; init; } = "";
    public string Street { get; init; } = "";
    public string City { get; init; } = "";
    public string PostalCode { get; init; } = "";
    public string Country { get; init; } = "";
    public string Note { get; init; } = "";

    public string DisplayName
    {
        get
        {
            string name = $"{FirstName} {LastName}".Trim();
            return name.Length > 0 ? name : Company.Length > 0 ? Company : Emails.FirstOrDefault() ?? "";
        }
    }
}

/// <summary>Reads and writes vCard 3.0, RFC 2426.</summary>
public static class ContactItem
{
    public static string Write(ContactData contact)
    {
        var text = new StringBuilder("BEGIN:VCARD\r\nVERSION:3.0\r\n");

        void Add(string name, params string[] values)
        {
            if (values.Any(value => value.Length > 0))
                text.Append(name).Append(':').AppendJoin(';', values.Select(Escape)).Append("\r\n");
        }

        text.Append("N:").AppendJoin(';', new[] { contact.LastName, contact.FirstName, "", "", "" }.Select(Escape)).Append("\r\n");
        text.Append("FN:").Append(Escape(contact.DisplayName)).Append("\r\n");
        Add("ORG", contact.Company);
        Add("TITLE", contact.JobTitle);
        foreach (string email in contact.Emails)
            Add("EMAIL;TYPE=INTERNET", email);
        Add("TEL;TYPE=CELL", contact.Mobile);
        Add("TEL;TYPE=WORK", contact.WorkPhone);
        Add("TEL;TYPE=HOME", contact.HomePhone);
        Add("ADR;TYPE=WORK", "", "", contact.Street, contact.City, "", contact.PostalCode, contact.Country);
        Add("NOTE", contact.Note);

        return text.Append("END:VCARD\r\n").ToString();
    }

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").ReplaceLineEndings("\\n");

    public static ContactData Parse(string id, string content)
    {
        var contact = new ContactData { Id = id };
        var emails = new List<string>();

        // A line which begins with a space continues the one before.
        foreach (string line in content.Replace("\r\n", "\n").Replace("\n ", "").Replace("\n\t", "").Split('\n'))
        {
            int colon = line.IndexOf(':');
            if (colon < 0)
                continue;

            string[] name = line[..colon].ToUpperInvariant().Split(';');
            string[] values = [.. Split(line[(colon + 1)..]), "", "", "", "", "", "", ""];
            bool Has(string type) => name.Skip(1).Any(parameter => parameter.Contains(type));

            // A group such as item1.EMAIL is used by Apple.
            contact = name[0][(name[0].IndexOf('.') + 1)..] switch
            {
                "N" => contact with { LastName = values[0], FirstName = values[1] },
                "ORG" => contact with { Company = values[0] },
                "TITLE" => contact with { JobTitle = values[0] },
                "TEL" when Has("CELL") => contact with { Mobile = values[0] },
                "TEL" when Has("HOME") => contact with { HomePhone = values[0] },
                "TEL" => contact with { WorkPhone = values[0] },
                "ADR" => contact with { Street = values[2], City = values[3], PostalCode = values[5], Country = values[6] },
                "NOTE" => contact with { Note = values[0] },
                _ => contact
            };

            if (name[0].EndsWith("EMAIL") && values[0].Length > 0)
                emails.Add(values[0]);
        }

        return contact with { Emails = [.. emails] };
    }

    private static List<string> Split(string text)
    {
        var parts = new List<string>();
        var current = new StringBuilder();

        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\\' && i + 1 < text.Length)
            {
                i++;
                current.Append(text[i] is 'n' or 'N' ? '\n' : text[i]);
            }
            else if (text[i] == ';')
            {
                parts.Add(current.ToString());
                current.Clear();
            }
            else
                current.Append(text[i]);
        }

        parts.Add(current.ToString());
        return parts;
    }
}
