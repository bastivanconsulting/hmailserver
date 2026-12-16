// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Text;
using System.Xml.Linq;

namespace hMailServer.Web.ActiveSync;

/// <summary>
/// The binary form of XML which mobile devices send and expect, as described in MS-ASWBXML. The
/// names of the code pages are used as namespaces. Data which is not text is an annotation.
/// </summary>
public static class Wbxml
{
    private const int MaxDepth = 64;
    private const byte SwitchPage = 0x00, End = 0x01, InlineString = 0x03, Opaque = 0xC3, HasContent = 0x40, HasAttributes = 0x80;

    private static readonly Dictionary<int, (string Name, string Tags)> Pages = new()
    {
        [0] = ("AirSync", "05 Sync 06 Responses 07 Add 08 Change 09 Delete 0A Fetch 0B SyncKey 0C ClientId 0D ServerId 0E Status 0F Collection 10 Class 12 CollectionId 13 GetChanges 14 MoreAvailable 15 WindowSize 16 Commands 17 Options 18 FilterType 19 Truncation 1B Conflict 1C Collections 1D ApplicationData 1E DeletesAsMoves 20 Supported 21 SoftDelete 22 MIMESupport 23 MIMETruncation 24 Wait 25 Limit 26 Partial 27 ConversationMode 28 MaxItems 29 HeartbeatInterval"),
        [1] = ("Contacts", "05 Anniversary 06 AssistantName 07 AssistantPhoneNumber 08 Birthday 0C Business2PhoneNumber 0D BusinessAddressCity 0E BusinessAddressCountry 0F BusinessAddressPostalCode 10 BusinessAddressState 11 BusinessAddressStreet 12 BusinessFaxNumber 13 BusinessPhoneNumber 14 CarPhoneNumber 15 Categories 16 Category 17 Children 18 Child 19 CompanyName 1A Department 1B Email1Address 1C Email2Address 1D Email3Address 1E FileAs 1F FirstName 20 Home2PhoneNumber 21 HomeAddressCity 22 HomeAddressCountry 23 HomeAddressPostalCode 24 HomeAddressState 25 HomeAddressStreet 26 HomeFaxNumber 27 HomePhoneNumber 28 JobTitle 29 LastName 2A MiddleName 2B MobilePhoneNumber 2C OfficeLocation 2D OtherAddressCity 2E OtherAddressCountry 2F OtherAddressPostalCode 30 OtherAddressState 31 OtherAddressStreet 32 PagerNumber 33 RadioPhoneNumber 34 Spouse 35 Suffix 36 Title 37 WebPage 38 YomiCompanyName 39 YomiFirstName 3A YomiLastName 3C Picture 3D Alias 3E WeightedRank"),
        [2] = ("Email", "0F DateReceived 11 DisplayTo 12 Importance 13 MessageClass 14 Subject 15 Read 16 To 17 Cc 18 From 19 ReplyTo 1A AllDayEvent 1B Categories 1C Category 1D DtStamp 1E EndTime 1F InstanceType 20 BusyStatus 21 Location 22 MeetingRequest 23 Organizer 24 RecurrenceId 25 Reminder 26 ResponseRequested 27 Recurrences 28 Recurrence 29 Type 2A Until 2B Occurrences 2C Interval 2D DayOfWeek 2E DayOfMonth 2F WeekOfMonth 30 MonthOfYear 31 StartTime 32 Sensitivity 33 TimeZone 34 GlobalObjId 35 ThreadTopic 39 InternetCPID 3A Flag 3B FlagStatus 3C ContentClass 3D FlagType 3E CompleteTime 3F DisallowNewTimeProposal"),
        [4] = ("Calendar", "05 TimeZone 06 AllDayEvent 07 Attendees 08 Attendee 09 Email 0A Name 0D BusyStatus 0E Categories 0F Category 11 DtStamp 12 EndTime 13 Exception 14 Exceptions 15 Deleted 16 ExceptionStartTime 17 Location 18 MeetingStatus 19 OrganizerEmail 1A OrganizerName 1B Recurrence 1C Type 1D Until 1E Occurrences 1F Interval 20 DayOfWeek 21 DayOfMonth 22 WeekOfMonth 23 MonthOfYear 24 Reminder 25 Sensitivity 26 Subject 27 StartTime 28 UID 29 AttendeeStatus 2A AttendeeType 33 DisallowNewTimeProposal 34 ResponseRequested 35 AppointmentReplyTime 36 ResponseType 37 CalendarType 38 IsLeapMonth 39 FirstDayOfWeek 3A OnlineMeetingConfLink 3B OnlineMeetingExternalLink"),
        [5] = ("Move", "05 MoveItems 06 Move 07 SrcMsgId 08 SrcFldId 09 DstFldId 0A Response 0B Status 0C DstMsgId"),
        [6] = ("GetItemEstimate", "05 GetItemEstimate 06 Version 07 Collections 08 Collection 09 Class 0A CollectionId 0B DateTime 0C Estimate 0D Response 0E Status"),
        [7] = ("FolderHierarchy", "07 DisplayName 08 ServerId 09 ParentId 0A Type 0C Status 0E Changes 0F Add 10 Delete 11 Update 12 SyncKey 13 FolderCreate 14 FolderDelete 15 FolderUpdate 16 FolderSync 17 Count"),
        [8] = ("MeetingResponse", "05 CalendarId 06 CollectionId 07 MeetingResponse 08 RequestId 09 Request 0A Result 0B Status 0C UserResponse 0E InstanceId"),
        [9] = ("Tasks", "08 Categories 09 Category 0A Complete 0B DateCompleted 0C DueDate 0D UtcDueDate 0E Importance 0F Recurrence 10 Type 11 Start 12 Until 13 Occurrences 14 Interval 15 DayOfMonth 16 DayOfWeek 17 WeekOfMonth 18 MonthOfYear 19 Regenerate 1A DeadOccur 1B ReminderSet 1C ReminderTime 1D Sensitivity 1E StartDate 1F UtcStartDate 20 Subject 22 OrdinalDate 23 SubOrdinalDate 24 CalendarType 25 IsLeapMonth 26 FirstDayOfWeek"),
        [10] = ("ResolveRecipients", "05 ResolveRecipients 06 Response 07 Status 08 Type 09 Recipient 0A DisplayName 0B EmailAddress 0C Certificates 0D Certificate 0E MiniCertificate 0F Options 10 To 11 CertificateRetrieval 12 RecipientCount 13 MaxCertificates 14 MaxAmbiguousRecipients 15 CertificateCount 16 Availability 17 StartTime 18 EndTime 19 MergedFreeBusy 1A Picture 1B MaxSize 1C Data 1D MaxPictures"),
        [12] = ("Contacts2", "05 CustomerId 06 GovernmentId 07 IMAddress 08 IMAddress2 09 IMAddress3 0A ManagerName 0B CompanyMainPhone 0C AccountName 0D NickName 0E MMS"),
        [13] = ("Ping", "05 Ping 07 Status 08 HeartbeatInterval 09 Folders 0A Folder 0B Id 0C Class 0D MaxFolders"),
        [14] = ("Provision", "05 Provision 06 Policies 07 Policy 08 PolicyType 09 PolicyKey 0A Data 0B Status 0C RemoteWipe 0D EASProvisionDoc 0E DevicePasswordEnabled 0F AlphanumericDevicePasswordRequired 10 RequireStorageCardEncryption 11 PasswordRecoveryEnabled 13 AttachmentsEnabled 14 MinDevicePasswordLength 15 MaxInactivityTimeDeviceLock 16 MaxDevicePasswordFailedAttempts 17 MaxAttachmentSize 18 AllowSimpleDevicePassword 19 DevicePasswordExpiration 1A DevicePasswordHistory"),
        [15] = ("Search", "05 Search 07 Store 08 Name 09 Query 0A Options 0B Range 0C Status 0D Response 0E Result 0F Properties 10 Total 11 EqualTo 12 Value 13 And 14 Or 15 FreeText 17 DeepTraversal 18 LongId 19 RebuildResults 1A LessThan 1B GreaterThan 1E UserName 1F Password 20 ConversationId 21 Picture 22 MaxSize 23 MaxPictures"),
        [16] = ("GAL", "05 DisplayName 06 Phone 07 Office 08 Title 09 Company 0A Alias 0B FirstName 0C LastName 0D HomePhone 0E MobilePhone 0F EmailAddress 10 Picture 11 Status 12 Data"),
        [17] = ("AirSyncBase", "05 BodyPreference 06 Type 07 TruncationSize 08 AllOrNone 0A Body 0B Data 0C EstimatedDataSize 0D Truncated 0E Attachments 0F Attachment 10 DisplayName 11 FileReference 12 Method 13 ContentId 14 ContentLocation 15 IsInline 16 NativeBodyType 17 ContentType 18 Preview 19 BodyPartPreference 1A BodyPart 1B Status"),
        [18] = ("Settings", "05 Settings 06 Status 07 Get 08 Set 09 Oof 0A OofState 0B StartTime 0C EndTime 0D OofMessage 0E AppliesToInternal 0F AppliesToExternalKnown 10 AppliesToExternalUnknown 11 Enabled 12 ReplyMessage 13 BodyType 14 DevicePassword 15 Password 16 DeviceInformation 17 Model 18 IMEI 19 FriendlyName 1A OS 1B OSLanguage 1C PhoneNumber 1D UserInformation 1E EmailAddresses 1F SMTPAddress 20 UserAgent 21 EnableOutboundSMS 22 MobileOperator 23 PrimarySmtpAddress 24 Accounts 25 Account 26 AccountId 27 AccountName 28 UserDisplayName 29 SendDisabled 2B RightsManagementInformation"),
        [20] = ("ItemOperations", "05 ItemOperations 06 Fetch 07 Store 08 Options 09 Range 0A Total 0B Properties 0C Data 0D Status 0E Response 0F Version 10 Schema 11 Part 12 EmptyFolderContents 13 DeleteSubFolders 14 UserName 15 Password 16 Move 17 DstFldId 18 ConversationId 19 MoveAlways"),
        [21] = ("ComposeMail", "05 SendMail 06 SmartForward 07 SmartReply 08 SaveInSentItems 09 ReplaceMime 0B Source 0C FolderId 0D ItemId 0E LongId 0F InstanceId 10 MIME 11 ClientId 12 Status 13 AccountId"),
        [22] = ("Email2", "05 UmCallerID 06 UmUserNotes 07 UmAttDuration 08 UmAttOrder 09 ConversationId 0A ConversationIndex 0B LastVerbExecuted 0C LastVerbExecutionTime 0D ReceivedAsBcc 0E Sender 0F CalendarType 10 IsLeapMonth 11 AccountId 12 FirstDayOfWeek 13 MeetingMessageType")
    };

    private static readonly Dictionary<(int Page, int Token), XName> Names = [];
    private static readonly Dictionary<XName, (int Page, int Token)> Tokens = [];

    static Wbxml()
    {
        foreach ((int page, (string space, string tags)) in Pages)
        {
            string[] parts = tags.Split(' ');
            for (int i = 0; i < parts.Length; i += 2)
            {
                int token = Convert.ToInt32(parts[i], 16);
                XName name = XName.Get(parts[i + 1], space);
                Names[(page, token)] = name;
                Tokens[name] = (page, token);
            }
        }
    }

    /// <summary>All tokens, for the tests.</summary>
    public static IEnumerable<(int Page, int Token, string Name)> AllTokens => Names.Select(pair => (pair.Key.Page, pair.Key.Token, pair.Value.LocalName));

    public static XElement Decode(ReadOnlySpan<byte> data)
    {
        int position = 0;

        // Version, public identifier, character set and the string table, which is not used.
        ReadByte(data, ref position);
        ReadNumber(data, ref position);
        ReadNumber(data, ref position);
        int tableLength = ReadNumber(data, ref position);
        position += tableLength;

        int page = 0;
        XElement? root = null, current = null;
        int depth = 0;

        while (position < data.Length)
        {
            byte token = ReadByte(data, ref position);

            switch (token)
            {
                case SwitchPage:
                    page = ReadByte(data, ref position);
                    break;

                case End:
                    if (current == null)
                        throw new InvalidDataException("Unexpected end of an element.");
                    current = current.Parent;
                    depth--;
                    if (current == null)
                        return root!;
                    break;

                case InlineString:
                {
                    int length = data[position..].IndexOf((byte)0);
                    if (length < 0 || current == null)
                        throw new InvalidDataException("A text is not complete.");
                    AddText(current, Encoding.UTF8.GetString(data.Slice(position, length)));
                    position += length + 1;
                    break;
                }

                case Opaque:
                {
                    int length = ReadNumber(data, ref position);
                    if (length > data.Length - position || current == null)
                        throw new InvalidDataException("The data is not complete.");
                    byte[] bytes = data.Slice(position, length).ToArray();
                    current.AddAnnotation(bytes);
                    if (current.Name != XName.Get("MIME", "ComposeMail"))
                        AddText(current, Encoding.UTF8.GetString(bytes));
                    position += length;
                    break;
                }

                default:
                {
                    if ((token & HasAttributes) != 0)
                        throw new InvalidDataException("Attributes are not used.");

                    // Newer devices can send more than is known here, which is then ignored.
                    XName name = Names.TryGetValue((page, token & 0x3F), out XName? known) ? known : XName.Get($"Unknown{page:X2}{token & 0x3F:X2}", "Unknown");
                    var element = new XElement(name);
                    current?.Add(element);
                    root ??= element;

                    if ((token & HasContent) != 0)
                    {
                        if (++depth > MaxDepth)
                            throw new InvalidDataException("There are too many levels.");
                        current = element;
                    }
                    else if (current == null)
                        return root;
                    break;
                }
            }
        }

        throw new InvalidDataException("The document is not complete.");
    }

    /// <summary>XML does not allow control characters, and neither does anyone need them.</summary>
    private static void AddText(XElement element, string text) =>
        element.Add(new XText(string.Concat(text.Where(character => character is '\t' or '\n' or '\r' || !char.IsControl(character)))));

    private static byte ReadByte(ReadOnlySpan<byte> data, ref int position) =>
        position < data.Length ? data[position++] : throw new InvalidDataException("The document is not complete.");

    private static int ReadNumber(ReadOnlySpan<byte> data, ref int position)
    {
        int value = 0;
        for (int i = 0; i < 4; i++)
        {
            byte next = ReadByte(data, ref position);
            value = (value << 7) | (next & 0x7F);
            if ((next & 0x80) == 0)
                return value;
        }
        throw new InvalidDataException("A number is too large.");
    }

    public static byte[] Encode(XElement root)
    {
        // WBXML 1.3, unknown public identifier, UTF-8 and no string table.
        var output = new MemoryStream();
        output.Write([0x03, 0x01, 0x6A, 0x00]);
        int page = 0;
        Write(root, output, ref page);
        return output.ToArray();
    }

    private static void Write(XElement element, MemoryStream output, ref int page)
    {
        if (!Tokens.TryGetValue(element.Name, out (int Page, int Token) token))
            throw new InvalidOperationException("Unknown element: " + element.Name);

        if (token.Page != page)
        {
            page = token.Page;
            output.Write([SwitchPage, (byte)page]);
        }

        byte[]? data = element.Annotation<byte[]>();
        bool empty = data == null && element.IsEmpty;
        output.WriteByte((byte)(token.Token | (empty ? 0 : HasContent)));
        if (empty)
            return;

        if (data != null)
        {
            output.WriteByte(Opaque);
            WriteNumber(output, data.Length);
            output.Write(data);
        }
        else if (!element.HasElements)
        {
            output.WriteByte(InlineString);
            output.Write(Encoding.UTF8.GetBytes(element.Value.Replace("\0", "")));
            output.WriteByte(0);
        }
        else
        {
            foreach (XElement child in element.Elements())
                Write(child, output, ref page);
        }

        output.WriteByte(End);
    }

    private static void WriteNumber(MemoryStream output, int value)
    {
        for (int shift = 28; shift > 0; shift -= 7)
        {
            if (value >> shift != 0)
                output.WriteByte((byte)(((value >> shift) & 0x7F) | 0x80));
        }
        output.WriteByte((byte)(value & 0x7F));
    }
}
