# Copyright (c) 2026 Bastivan Consulting SAS.
"""Tests of the ActiveSync endpoint with a simulated phone (user B).

User A is only used through the web API, to send mail and invitations to the
phone's mailbox. ActiveSync must be enabled on the server under test.
"""

import base64
import struct
import threading
import time
import unittest
import uuid

from activesync_client import (
    AIRSYNC,
    AIRSYNC_BASE,
    CALENDAR,
    COMPOSE_MAIL,
    CONTACTS,
    EMAIL,
    FOLDER_HIERARCHY,
    ITEM_OPERATIONS,
    MEETING_RESPONSE,
    MOVE,
    PING,
    SEARCH,
    SETTINGS,
    ActiveSyncDevice,
)
from web_client import WebTestCase, find_message

FOLDER_TYPE_INBOX = '2'
FOLDER_TYPE_DELETED_ITEMS = '4'
FOLDER_TYPE_CALENDAR = '8'
FOLDER_TYPE_CONTACTS = '9'
EXPECTED_FOLDER_TYPES = {'2', '3', '4', '5', '8', '9'}
STATUS_SUCCESS = '1'


class DeviceTestCase(WebTestCase):
    """Gives every test a fresh, provisioned device with its folder list."""

    def setUp(self):
        self.device = self.new_device()
        self.provision_response = self.device.provision()
        self.folder_response = self.device.folder_sync()
        self.folders = {
            folder.value_of('Type'): folder.value_of('ServerId')
            for folder in self.folder_response.descendants('Add')
        }
        self.inbox = self.folders.get(FOLDER_TYPE_INBOX)

    def new_device(self, password=None):
        return ActiveSyncDevice(
            self.settings,
            self.settings.user_b,
            password or self.settings.password_b,
            'DEV' + uuid.uuid4().hex[:8])

    def inbox_items(self):
        """Full sync of the inbox, as {subject: (server id, ApplicationData)}."""
        items = self.device.full_sync(self.inbox)
        return {
            data.value_of('Subject'): (server_id, data)
            for server_id, data in items.items()
        }

    def deliver(self, subject, attachment=None):
        files = ()
        if attachment is not None:
            files = [('a b.txt', 'text/plain', attachment)]
        return self.mail_a_to_b(subject, f'<p>é body of {subject}</p>', files)

    def web_inbox(self):
        return self.client_b.get('/api/messages?folder=INBOX&take=100').json

    def command_ids(self, collection, command):
        return [item.value_of('ServerId') for item in collection.descendants(command)]


class ProtocolTests(DeviceTestCase):
    def test_wrong_password_gets_a_basic_challenge(self):
        device = self.new_device(password='wrong-password')
        device.send('', method='OPTIONS')
        self.assertEqual(401, device.last_status)
        self.assertIn('Basic', device.last_headers['WWW-Authenticate'])

    def test_options_announces_version_14_1(self):
        self.device.send('', method='OPTIONS')
        self.assertEqual(200, self.device.last_status)
        self.assertIn('14.1', self.device.last_headers['MS-ASProtocolVersions'])

    def test_provision(self):
        response = self.device.provision()
        self.assertEqual(STATUS_SUCCESS, response.value_of('Status'))
        self.assertIsNotNone(
            response.child('Policies', 'Policy', 'Data'), self.device.last_body)

    def test_folder_sync_lists_the_standard_folders(self):
        self.assertEqual(STATUS_SUCCESS, self.folder_response.value_of('Status'))
        self.assertLessEqual(EXPECTED_FOLDER_TYPES, set(self.folders), self.folders)

    def test_folder_sync_without_changes(self):
        key = self.folder_response.value_of('SyncKey')
        response = self.device.folder_sync(key)
        self.assertEqual('0', response.value_of('Changes', 'Count'))
        self.assertEqual(key, response.value_of('SyncKey'))

    def test_folder_sync_with_unknown_key(self):
        response = self.device.folder_sync('77')
        self.assertEqual('9', response.value_of('Status'))

    def test_settings(self):
        response = self.device.send('Settings', [
            SETTINGS + 'Settings',
            [SETTINGS + 'UserInformation', [SETTINGS + 'Get']],
            [SETTINGS + 'DeviceInformation',
             [SETTINGS + 'Set', [SETTINGS + 'Model', 'x']]],
        ])
        self.assertEqual(
            self.settings.user_b, response.descendants('SMTPAddress')[0].value)
        self.assertEqual(
            STATUS_SUCCESS, response.value_of('DeviceInformation', 'Status'))

    def test_folder_create_and_delete(self):
        key = self.device.folder_sync('0').value_of('SyncKey')
        created = self.device.send('FolderCreate', [
            FOLDER_HIERARCHY + 'FolderCreate',
            [FOLDER_HIERARCHY + 'SyncKey', key],
            [FOLDER_HIERARCHY + 'ParentId', '0'],
            [FOLDER_HIERARCHY + 'DisplayName', 'Phone ' + self.suffix],
            [FOLDER_HIERARCHY + 'Type', 12],
        ])
        self.assertEqual(STATUS_SUCCESS, created.value_of('Status'))
        self.assertTrue(created.value_of('ServerId'))
        deleted = self.device.send('FolderDelete', [
            FOLDER_HIERARCHY + 'FolderDelete',
            [FOLDER_HIERARCHY + 'SyncKey', created.value_of('SyncKey')],
            [FOLDER_HIERARCHY + 'ServerId', created.value_of('ServerId')],
        ])
        self.assertEqual(STATUS_SUCCESS, deleted.value_of('Status'))

    def test_full_mime_body(self):
        self.deliver('mime ' + self.suffix)
        self.device.sync_keys[self.inbox] = '0'
        self.device.sync(self.inbox)
        response = self.device.send('Sync', [
            AIRSYNC + 'Sync',
            [AIRSYNC + 'Collections',
             [AIRSYNC + 'Collection',
              [AIRSYNC + 'SyncKey', '1'],
              [AIRSYNC + 'CollectionId', self.inbox],
              [AIRSYNC + 'GetChanges'],
              [AIRSYNC + 'WindowSize', 1],
              [AIRSYNC + 'Options',
               [AIRSYNC + 'MIMESupport', 2],
               [AIRSYNC_BASE + 'BodyPreference', [AIRSYNC_BASE + 'Type', 4]]]]],
        ])
        body = response.descendants('Body')[0]
        self.assertEqual('4', body.value_of('Type'))
        self.assertIn('MIME-Version', body.value_of('Data'))

    def test_compact_request(self):
        # Base64 query string: protocol version 14.1 (141), command 9
        # (FolderSync), locale 0, device id of 4 bytes, no policy key and the
        # device type "WP".
        compact = (bytes([141, 9, 0, 0]) + bytes([4]) + b'\x01\x02\x03\x04'
                   + b'\x00' + b'\x02WP')
        response = self.device.send(
            '',
            [FOLDER_HIERARCHY + 'FolderSync', [FOLDER_HIERARCHY + 'SyncKey', '0']],
            query=base64.b64encode(compact).decode())
        self.assertEqual(200, self.device.last_status)
        self.assertEqual(STATUS_SUCCESS, response.value_of('Status'))

    def test_invalid_requests_are_rejected(self):
        invalid_payloads = {
            'truncated document': b'\x03\x01\x6a\x00\x45',
            'zero bytes': b'\x00' * 50,
            'too many unclosed tags': b'\x03\x01\x6a\x00' + b'\x45' * 5000,
            'garbage': b'\xff' * 30,
        }
        for label, payload in invalid_payloads.items():
            with self.subTest(label):
                self.device.send('Sync', raw=payload)
                self.assertEqual(400, self.device.last_status)


class MailTests(DeviceTestCase):
    def test_all_messages_are_synced_in_pages_of_three(self):
        subjects = [f'batch{index} {self.suffix}' for index in range(4)]
        for subject in subjects:
            self.deliver(subject)
        items = self.device.full_sync(self.inbox, window=3)
        total = self.web_inbox()['total']
        self.assertEqual(total, len(items))
        synced = {data.value_of('Subject') for data in items.values()}
        self.assertLessEqual(set(subjects), synced)

    def test_html_body(self):
        subject = 'body ' + self.suffix
        self.deliver(subject)
        _, data = self.inbox_items()[subject]
        self.assertIn('é body', data.value_of('Body', 'Data'))
        self.assertEqual('2', data.value_of('Body', 'Type'))

    def test_attachment_is_listed(self):
        subject = 'attached ' + self.suffix
        self.deliver(subject, b'piece4')
        _, data = self.inbox_items()[subject]
        self.assertEqual(
            'a b.txt', data.value_of('Attachments', 'Attachment', 'DisplayName'))

    def test_attachment_download(self):
        subject = 'download ' + self.suffix
        self.deliver(subject, b'piece4')
        _, data = self.inbox_items()[subject]
        reference = data.value_of('Attachments', 'Attachment', 'FileReference')
        response = self.device.send('ItemOperations', [
            ITEM_OPERATIONS + 'ItemOperations',
            [ITEM_OPERATIONS + 'Fetch',
             [ITEM_OPERATIONS + 'Store', 'Mailbox'],
             [AIRSYNC_BASE + 'FileReference', reference]],
        ])
        content = base64.b64decode(response.descendants('Data')[0].value)
        self.assertEqual(b'piece4', content)

    def test_sync_without_changes_gets_an_empty_response(self):
        self.deliver('quiet ' + self.suffix)
        self.inbox_items()
        self.assertIsNone(self.device.sync(self.inbox))
        self.assertEqual(200, self.device.last_status)
        self.assertEqual(b'', self.device.last_body)

    def test_read_and_flag_are_sent_to_the_server(self):
        subject = 'flagging ' + self.suffix
        self.deliver(subject)
        server_id, _ = self.inbox_items()[subject]
        collection = self.device.sync(self.inbox, [[
            AIRSYNC + 'Change',
            [AIRSYNC + 'ServerId', server_id],
            [AIRSYNC + 'ApplicationData',
             [EMAIL + 'Read', 1],
             [EMAIL + 'Flag', [EMAIL + 'FlagStatus', 2]]],
        ]])
        message = [
            item for item in self.web_inbox()['messages']
            if item['subject'] == subject
        ][0]
        self.assertTrue(message['read'], message)
        self.assertTrue(message['flagged'], message)
        self.assertIsNone(collection.child('Commands'), self.device.last_body)

    def test_read_state_changed_in_the_web_client_reaches_the_phone(self):
        subject = 'webread ' + self.suffix
        self.deliver(subject)
        server_id, _ = self.inbox_items()[subject]
        uid = int(server_id.split(':')[1])
        self.client_b.post('/api/messages/flag', {
            'folder': 'INBOX', 'uids': [uid], 'flag': 'read', 'set': True,
        })
        collection = self.device.sync(self.inbox)
        changes = [
            (item.name, item.value_of('ServerId'),
             item.value_of('ApplicationData', 'Read'))
            for item in collection.child('Commands')
        ]
        self.assertEqual([(AIRSYNC + 'Change', server_id, '1')], changes)

    def trash_in_web_client(self, subject):
        server_id, _ = self.inbox_items()[subject]
        uid = int(server_id.split(':')[1])
        response = self.client_b.post('/api/messages/move', {
            'folder': 'INBOX', 'uids': [uid], 'target': '@trash',
        })
        self.assertEqual(200, response.status, response)
        return server_id

    def test_message_deleted_in_the_web_client_is_deleted_on_the_phone(self):
        subject = 'webdelete ' + self.suffix
        self.deliver(subject)
        server_id = self.trash_in_web_client(subject)
        collection = self.device.sync(self.inbox)
        self.assertEqual([server_id], self.command_ids(collection, 'Delete'))

    def test_lost_response_is_replayed(self):
        subject = 'replay ' + self.suffix
        self.deliver(subject)
        server_id = self.trash_in_web_client(subject)
        previous_key = self.device.sync_keys[self.inbox]
        self.device.sync(self.inbox)
        self.device.sync_keys[self.inbox] = previous_key
        collection = self.device.sync(self.inbox)
        self.assertEqual(STATUS_SUCCESS, collection.value_of('Status'))
        self.assertEqual([server_id], self.command_ids(collection, 'Delete'))

    def test_invalid_sync_key(self):
        collection = self.device.sync(self.inbox, key='999')
        self.assertEqual('3', collection.value_of('Status'))

    def test_delete_from_the_phone(self):
        subject = 'phonedelete ' + self.suffix
        self.deliver(subject)
        server_id, _ = self.inbox_items()[subject]
        self.device.sync(self.inbox, [[AIRSYNC + 'Delete', [AIRSYNC + 'ServerId', server_id]]])
        self.assertIsNone(find_message(self.client_b, subject, attempts=1))

    def test_move_item(self):
        subject = 'move ' + self.suffix
        self.deliver(subject)
        server_id, _ = self.inbox_items()[subject]
        target = self.folders[FOLDER_TYPE_DELETED_ITEMS]
        response = self.device.send('MoveItems', [
            MOVE + 'MoveItems',
            [MOVE + 'Move',
             [MOVE + 'SrcMsgId', server_id],
             [MOVE + 'SrcFldId', self.inbox],
             [MOVE + 'DstFldId', target]],
        ])
        self.assertEqual('3', response.value_of('Response', 'Status'))
        self.assertTrue(response.value_of('Response', 'DstMsgId').startswith(target))

    def phone_mime(self, subject):
        return (
            'From: spoofed@other.test\r\n'
            f'To: {self.settings.user_a}\r\n'
            f'Subject: {subject}\r\n'
            'MIME-Version: 1.0\r\n'
            'Content-Type: text/plain; charset=utf-8\r\n'
            '\r\n'
            'Depuis le téléphone\r\n').encode()

    def test_send_mail_forces_the_real_sender(self):
        subject = 'phone ' + self.suffix
        self.device.send('SendMail', [
            COMPOSE_MAIL + 'SendMail',
            [COMPOSE_MAIL + 'ClientId', uuid.uuid4().hex],
            [COMPOSE_MAIL + 'SaveInSentItems'],
            [COMPOSE_MAIL + 'MIME', self.phone_mime(subject)],
        ])
        self.assertEqual(200, self.device.last_status)
        self.assertEqual(b'', self.device.last_body)
        received = find_message(self.client_a, subject)
        self.assertIsNotNone(received)
        self.assertEqual(self.settings.user_b, received['from']['email'], received)

    def test_smart_forward_keeps_the_original_and_its_attachment(self):
        original = 'forward-source ' + self.suffix
        forwarded = 'forwarded ' + self.suffix
        self.deliver(original, b'piece4')
        server_id, _ = self.inbox_items()[original]
        mime = self.phone_mime(forwarded)
        self.device.send('SmartForward', [
            COMPOSE_MAIL + 'SmartForward',
            [COMPOSE_MAIL + 'ClientId', uuid.uuid4().hex],
            [COMPOSE_MAIL + 'Source',
             [COMPOSE_MAIL + 'FolderId', self.inbox],
             [COMPOSE_MAIL + 'ItemId', server_id]],
            [COMPOSE_MAIL + 'SaveInSentItems'],
            [COMPOSE_MAIL + 'MIME', mime],
        ])
        received = find_message(self.client_a, forwarded)
        self.assertIsNotNone(received, self.device.last_body)
        self.assertTrue(received['hasAttachments'], received)
        html = self.client_a.get(
            f"/api/message/html?folder=INBOX&uid={received['uid']}").body
        self.assertIn('body of forward-source'.encode(), html)
        self.assertIn('téléphone'.encode(), html)

    def test_mailbox_search(self):
        token = 'search' + self.suffix
        self.deliver(token)
        response = self.device.send('Search', [
            SEARCH + 'Search',
            [SEARCH + 'Store',
             [SEARCH + 'Name', 'Mailbox'],
             [SEARCH + 'Query',
              [SEARCH + 'And',
               [AIRSYNC + 'CollectionId', self.inbox],
               [SEARCH + 'FreeText', token]]],
             [SEARCH + 'Options', [SEARCH + 'Range', '0-9']]],
        ])
        self.assertGreaterEqual(len(response.descendants('LongId')), 1, self.device.last_body)


class PingTests(DeviceTestCase):
    def ping_inbox(self, heartbeat):
        return self.device.send('Ping', [
            PING + 'Ping',
            [PING + 'HeartbeatInterval', heartbeat],
            [PING + 'Folders',
             [PING + 'Folder',
              [PING + 'Id', self.inbox],
              [PING + 'Class', 'Email']]],
        ])

    def test_heartbeat_below_the_minimum_is_corrected(self):
        self.device.full_sync(self.inbox)
        response = self.ping_inbox(5)
        self.assertEqual('5', response.value_of('Status'))
        self.assertEqual('60', response.value_of('HeartbeatInterval'))

    def test_new_message_wakes_the_ping(self):
        subject = 'wakeup ' + self.suffix
        self.device.full_sync(self.inbox)
        # A first ping with a folder list makes the server remember the list.
        self.ping_inbox(5)
        sender = threading.Timer(4, lambda: self.send_mail(
            self.client_a, self.settings.user_b, subject))
        sender.start()
        self.addCleanup(sender.join)
        started = time.time()
        # The folder list is left out: the server reuses the one of the last ping.
        response = self.device.send('Ping', [
            PING + 'Ping', [PING + 'HeartbeatInterval', 60]])
        elapsed = time.time() - started
        self.assertEqual('2', response.value_of('Status'), self.device.last_body)
        self.assertEqual(self.inbox, response.value_of('Folders', 'Folder'))
        self.assertLess(elapsed, 25)
        collection = self.device.sync(self.inbox)
        subjects = [
            item.value_of('ApplicationData', 'Subject')
            for item in collection.child('Commands')
        ]
        self.assertIn(subject, subjects)


class CalendarTests(DeviceTestCase):
    @classmethod
    def setUpClass(cls):
        """Create a weekly event in B's calendar and download it once."""
        super().setUpClass()
        cls.title = 'Weekly meeting ' + cls.suffix
        response = cls.client_b.post('/api/event', {
            'event': {
                'title': cls.title,
                'location': 'Room 1',
                'description': 'Agenda',
                'start': '2027-03-22T10:00:00',
                'end': '2027-03-22T11:00:00',
                'timeZone': 'Europe/Paris',
                'recurrence': {
                    'frequency': 'weekly',
                    'interval': 1,
                    'days': [1],
                    'count': 4,
                },
                'reminder': 15,
            },
            'notify': False,
        })
        cls.event_id = response.json['id']
        device = ActiveSyncDevice(
            cls.settings, cls.settings.user_b, cls.settings.password_b,
            'DEV' + uuid.uuid4().hex[:8])
        device.provision()
        folders = {
            folder.value_of('Type'): folder.value_of('ServerId')
            for folder in device.folder_sync().descendants('Add')
        }
        items = device.full_sync(folders[FOLDER_TYPE_CALENDAR])
        cls.event_data = items.get(cls.event_id)
        cls.time_zone = None
        if cls.event_data is not None:
            cls.time_zone = base64.b64decode(cls.event_data.value_of('TimeZone'))

    def setUp(self):
        super().setUp()
        self.calendar = self.folders[FOLDER_TYPE_CALENDAR]
        self.assertIsNotNone(
            self.event_data, 'The weekly event is missing from the phone calendar')

    def phone_event(self, title, uid, client_id):
        """An Add command: first Monday of each month, one occurrence deleted."""
        time_zone = base64.b64encode(self.time_zone).decode()
        return [
            AIRSYNC + 'Add',
            [AIRSYNC + 'ClientId', client_id],
            [AIRSYNC + 'ApplicationData',
             [CALENDAR + 'TimeZone', time_zone],
             [CALENDAR + 'StartTime', '20270705T120000Z'],
             [CALENDAR + 'EndTime', '20270705T130000Z'],
             [CALENDAR + 'Subject', title],
             [CALENDAR + 'UID', uid],
             [CALENDAR + 'AllDayEvent', 0],
             [CALENDAR + 'BusyStatus', 2],
             [CALENDAR + 'Reminder', 30],
             [CALENDAR + 'Location', 'Here'],
             [AIRSYNC_BASE + 'Body',
              [AIRSYNC_BASE + 'Type', 1],
              [AIRSYNC_BASE + 'Data', 'note']],
             [CALENDAR + 'Recurrence',
              [CALENDAR + 'Type', 3],
              [CALENDAR + 'Interval', 1],
              [CALENDAR + 'DayOfWeek', 2],
              [CALENDAR + 'WeekOfMonth', 1],
              [CALENDAR + 'Until', '20271231T000000Z']],
             [CALENDAR + 'Exceptions',
              [CALENDAR + 'Exception',
               [CALENDAR + 'Deleted', 1],
               [CALENDAR + 'ExceptionStartTime', '20270802T120000Z']]]],
        ]

    def add_phone_event(self, title):
        """Add the recurring event from the phone; return (Collection, Add command)."""
        self.device.full_sync(self.calendar)
        command = self.phone_event(title, uuid.uuid4().hex.upper(), uuid.uuid4().hex)
        collection = self.device.sync(self.calendar, [command])
        return collection, command

    def test_event_is_listed_in_the_calendar(self):
        self.assertIsNotNone(self.event_data)

    def test_time_zone_is_paris(self):
        zone = self.time_zone
        self.assertEqual(172, len(zone))
        self.assertEqual(-60, struct.unpack('<i', zone[:4])[0])
        self.assertEqual((0, 10, 0, 5), struct.unpack('<4H', zone[68:76]))
        self.assertEqual((0, 3, 0, 5), struct.unpack('<4H', zone[152:160]))
        self.assertEqual(-60, struct.unpack('<i', zone[168:])[0])

    def test_start_time_and_recurrence(self):
        data = self.event_data
        self.assertEqual('20270322T090000Z', data.value_of('StartTime'))
        self.assertEqual('1', data.value_of('Recurrence', 'Type'))
        self.assertEqual('2', data.value_of('Recurrence', 'DayOfWeek'))
        self.assertEqual('4', data.value_of('Recurrence', 'Occurrences'))

    def test_event_added_on_the_phone(self):
        title = 'Phone appointment ' + self.suffix
        collection, command = self.add_phone_event(title)
        client_id = command[1][1]
        self.assertEqual(STATUS_SUCCESS, collection.value_of('Responses', 'Add', 'Status'))
        self.assertEqual(client_id, collection.value_of('Responses', 'Add', 'ClientId'))
        event_id = collection.value_of('Responses', 'Add', 'ServerId')
        listing = self.client_b.get(
            '/api/events?from=2027-07-01T00:00:00Z&to=2027-11-01T00:00:00Z').json
        starts = [item['start'] for item in listing if item['id'] == event_id]
        # First Monday of the month at 14:00 Paris time (summer and winter time),
        # without the deleted occurrence of 2 August.
        self.assertEqual([
            '2027-07-05T12:00:00Z',
            '2027-09-06T12:00:00Z',
            '2027-10-04T12:00:00Z',
        ], starts)

    def test_resending_an_add_does_not_duplicate_the_event(self):
        title = 'Phone resend ' + self.suffix
        self.device.full_sync(self.calendar)
        previous_key = self.device.sync_keys[self.calendar]
        command = self.phone_event(title, uuid.uuid4().hex.upper(), '42')
        self.device.sync(self.calendar, [command])
        self.device.sync_keys[self.calendar] = previous_key
        self.device.sync(self.calendar, [command])
        listing = self.client_b.get(
            '/api/events?from=2027-07-01T00:00:00Z&to=2027-07-30T00:00:00Z').json
        matches = [item for item in listing if item['title'] == title]
        self.assertEqual(1, len(matches), listing)

    def test_event_added_on_the_phone_is_read_back(self):
        collection, _ = self.add_phone_event('Phone read ' + self.suffix)
        event_id = collection.value_of('Responses', 'Add', 'ServerId')
        event = self.client_b.get('/api/event?id=' + event_id).json
        self.assertEqual('Europe/Paris', event['timeZone'])
        self.assertEqual('2027-07-05T14:00:00', event['start'])
        self.assertEqual(30, event['reminder'])
        self.assertEqual('note', event['description'])

    def test_partial_change_keeps_the_rest_of_the_event(self):
        collection, _ = self.add_phone_event('Phone change ' + self.suffix)
        event_id = collection.value_of('Responses', 'Add', 'ServerId')
        new_title = 'Renamed ' + self.suffix
        self.device.sync(self.calendar, [[
            AIRSYNC + 'Change',
            [AIRSYNC + 'ServerId', event_id],
            [AIRSYNC + 'ApplicationData',
             [CALENDAR + 'Subject', new_title],
             [CALENDAR + 'StartTime', '20270705T120000Z'],
             [CALENDAR + 'EndTime', '20270705T140000Z']],
        ]])
        event = self.client_b.get('/api/event?id=' + event_id).json
        self.assertEqual(new_title, event['title'])
        self.assertTrue(event['recurrence'])
        self.assertEqual(1, len(event['changes']))
        self.assertEqual('2027-07-05T16:00:00', event['end'])
        self.assertEqual('Here', event['location'])

    def test_event_deleted_on_the_phone(self):
        collection, _ = self.add_phone_event('Phone delete ' + self.suffix)
        event_id = collection.value_of('Responses', 'Add', 'ServerId')
        self.device.sync(self.calendar, [[
            AIRSYNC + 'Delete', [AIRSYNC + 'ServerId', event_id]]])
        response = self.client_b.get('/api/event?id=' + event_id)
        self.assertEqual(404, response.status, response)

    def test_all_day_event_reaches_the_phone(self):
        self.device.full_sync(self.calendar)
        created = self.client_b.post('/api/event', {
            'event': {
                'title': 'Holiday ' + self.suffix,
                'start': '2027-07-14T00:00:00',
                'end': '2027-07-15T00:00:00',
                'allDay': True,
            },
            'notify': False,
        })
        collection = self.device.sync(self.calendar)
        data = [
            item.child('ApplicationData') for item in collection.child('Commands')
            if item.value_of('ServerId') == created.json['id']
        ][0]
        self.assertEqual('1', data.value_of('AllDayEvent'))
        self.assertEqual('20270714T000000Z', data.value_of('StartTime'))
        self.assertEqual('20270715T000000Z', data.value_of('EndTime'))

    def test_all_day_event_created_on_the_phone(self):
        self.device.full_sync(self.calendar)
        time_zone = base64.b64encode(self.time_zone).decode()
        collection = self.device.sync(self.calendar, [[
            AIRSYNC + 'Add',
            [AIRSYNC + 'ClientId', '43'],
            [AIRSYNC + 'ApplicationData',
             [CALENDAR + 'TimeZone', time_zone],
             [CALENDAR + 'StartTime', '20270719T220000Z'],
             [CALENDAR + 'EndTime', '20270720T220000Z'],
             [CALENDAR + 'Subject', 'Phone day off ' + self.suffix],
             [CALENDAR + 'UID', uuid.uuid4().hex],
             [CALENDAR + 'AllDayEvent', 1]],
        ]])
        event_id = collection.value_of('Responses', 'Add', 'ServerId')
        event = self.client_b.get('/api/event?id=' + event_id).json
        self.assertTrue(event['allDay'], event)
        self.assertEqual('2027-07-20', event['start'][:10])
        self.assertEqual('2027-07-21', event['end'][:10])

    def receive_meeting_request(self):
        """A invites B through the web API; return the request item on the phone."""
        title = 'Phone invite ' + self.suffix + uuid.uuid4().hex[:3]
        self.inbox_items()
        self.client_a.post('/api/event', {
            'event': {
                'title': title,
                'start': '2027-08-10T09:00:00',
                'end': '2027-08-10T10:00:00',
                'timeZone': 'Europe/Paris',
                'guests': [{
                    'name': 'B',
                    'email': self.settings.user_b,
                    'status': 'needs-action',
                }],
            },
            'notify': True,
        })
        find_message(self.client_b, title)
        collection = self.device.sync(self.inbox)
        for item in collection.child('Commands'):
            if item.value_of('ApplicationData', 'Subject') == title:
                return item
        self.fail('The meeting request did not reach the phone')

    def test_meeting_request(self):
        item = self.receive_meeting_request()
        data = item.child('ApplicationData')
        self.assertEqual(
            'IPM.Schedule.Meeting.Request', data.value_of('MessageClass'))
        self.assertEqual(
            '2027-08-10T07:00:00.000Z',
            data.value_of('MeetingRequest', 'StartTime'))

    def test_meeting_response(self):
        item = self.receive_meeting_request()
        response = self.device.send('MeetingResponse', [
            MEETING_RESPONSE + 'MeetingResponse',
            [MEETING_RESPONSE + 'Request',
             [MEETING_RESPONSE + 'UserResponse', 1],
             [MEETING_RESPONSE + 'CollectionId', self.inbox],
             [MEETING_RESPONSE + 'RequestId', item.value_of('ServerId')]],
        ])
        self.assertEqual(STATUS_SUCCESS, response.value_of('Result', 'Status'))
        self.assertTrue(response.value_of('Result', 'CalendarId'))


class ContactTests(DeviceTestCase):
    def setUp(self):
        super().setUp()
        self.contacts = self.folders[FOLDER_TYPE_CONTACTS]
        self.last_name = 'Roux' + self.suffix
        self.email = f'lea{self.suffix}@x.test'

    def add_contact(self):
        self.device.full_sync(self.contacts)
        collection = self.device.sync(self.contacts, [[
            AIRSYNC + 'Add',
            [AIRSYNC + 'ClientId', '1'],
            [AIRSYNC + 'ApplicationData',
             [CONTACTS + 'FirstName', 'Léa'],
             [CONTACTS + 'LastName', self.last_name],
             [CONTACTS + 'Email1Address', f'"Léa" <{self.email}>'],
             [CONTACTS + 'MobilePhoneNumber', '0612']],
        ]])
        server_id = collection.value_of('Responses', 'Add', 'ServerId')
        self.addCleanup(
            self.device.sync, self.contacts,
            [[AIRSYNC + 'Delete', [AIRSYNC + 'ServerId', server_id]]])
        return server_id

    def test_contact_added_on_the_phone(self):
        server_id = self.add_contact()
        contacts = self.client_b.get('/api/contacts').json
        matches = [item for item in contacts if item['id'] == server_id]
        self.assertEqual(1, len(matches), contacts)
        self.assertEqual(self.last_name, matches[0]['lastName'])
        self.assertEqual([self.email], matches[0]['emails'])

    def test_directory_search(self):
        self.add_contact()
        response = self.device.send('Search', [
            SEARCH + 'Search',
            [SEARCH + 'Store',
             [SEARCH + 'Name', 'GAL'],
             [SEARCH + 'Query', self.last_name.lower()],
             [SEARCH + 'Options', [SEARCH + 'Range', '0-9']]],
        ])
        addresses = response.descendants('EmailAddress')
        self.assertTrue(addresses, self.device.last_body)
        self.assertEqual(self.email, addresses[0].value)


if __name__ == '__main__':
    unittest.main()
