# Copyright (c) 2026 Bastivan Consulting SAS.
"""Tests of the hMailWeb web API: session, mail, calendar and contacts."""

import unittest
import urllib.parse

from web_client import (
    WebTestCase,
    build_message,
    deliver_by_smtp,
    find_message,
    list_messages,
)

PDF_CONTENT = b'%PDF' * 3000
HOSTILE_HTML = (
    '<style>body{display:none}</style>'
    '<img src="http://tracker.test/a.png">'
    '<img src=x onerror=alert(1)>'
    '<a href="javascript:alert(1)">l</a>'
    '<form action=http://evil.test><input name=p></form>'
    '<div style="background:url(http://tracker.test/b);position:fixed">t</div>'
    '<iframe src=http://evil.test></iframe>'
    '<svg onload=alert(1)></svg>'
    '<meta http-equiv=refresh content="0;url=http://evil.test">'
    '<base href=http://evil.test>'
    '<a href="https://ok.test/x">good</a>'
)
FORBIDDEN_IN_SANITIZED_HTML = (
    'tracker',
    'onerror',
    'javascript:',
    '<form',
    '<input',
    '<iframe',
    'onload',
    'http-equiv',
    'evil.test',
    'position',
)


class SessionTests(WebTestCase):
    def test_folders_require_a_session(self):
        response = self.anonymous_client().get('/api/folders')
        self.assertEqual(401, response.status)

    def test_wrong_password_is_rejected(self):
        response = self.anonymous_client().logon(
            self.settings.user_a, 'wrong-password')
        self.assertEqual(401, response.status)
        self.assertEqual('badLogon', response.json['error'])

    def test_logon_requires_the_csrf_header(self):
        response = self.anonymous_client().logon(
            self.settings.user_a, self.settings.password_a, {'X-hMail': '0'})
        self.assertEqual(400, response.status)

    def test_logon_of_user_a(self):
        response = self.anonymous_client().logon(
            self.settings.user_a, self.settings.password_a)
        self.assertEqual(200, response.status, response)

    def test_session_cookie_flags(self):
        response = self.anonymous_client().logon(
            self.settings.user_a, self.settings.password_a)
        cookie = response.headers['Set-Cookie'].lower()
        self.assertIn('httponly', cookie)
        self.assertIn('samesite=strict', cookie)

    def test_logon_of_user_b(self):
        response = self.anonymous_client().logon(
            self.settings.user_b, self.settings.password_b)
        self.assertEqual(200, response.status, response)

    def test_folder_list_starts_with_the_inbox(self):
        response = self.client_a.get('/api/folders')
        self.assertEqual(200, response.status)
        self.assertEqual('inbox', response.json[0]['role'])

    def test_technical_folders_are_hidden(self):
        folders = self.client_a.get('/api/folders').json
        self.assertFalse(any('hMail' in folder['path'] for folder in folders), folders)

    def test_logoff_ends_the_session(self):
        client = self.logged_on_client(
            self.settings.user_b, self.settings.password_b)
        client.post('/api/logoff')
        self.assertEqual(401, client.get('/api/folders').status)


class MailTests(WebTestCase):
    """Send a message with two attachments from A to B and inspect it."""

    @classmethod
    def setUpClass(cls):
        super().setUpClass()
        cls.subject = 'Éà test ' + cls.suffix
        cls.send_response = cls.client_a.post_form(
            '/api/send',
            {
                'to': 'Bé <' + cls.settings.user_b + '>',
                'cc': '',
                'bcc': '',
                'subject': cls.subject,
                'html': '<p>Bonjour <b>B</b> é€</p><script>alert(1)</script>',
            },
            [
                ('café.txt', 'text/plain', b'contenu'),
                ('p.pdf', 'application/pdf', PDF_CONTENT),
            ])
        cls.received = find_message(cls.client_b, cls.subject)

    def uid_path(self, route, extra=''):
        return f"/api/{route}?folder=INBOX&uid={self.received['uid']}{extra}"

    def test_send_succeeds(self):
        self.assertEqual(200, self.send_response.status, self.send_response)

    def test_message_is_received(self):
        self.assertIsNotNone(self.received)

    def test_attachments_are_flagged(self):
        self.assertTrue(self.received['hasAttachments'], self.received)

    def test_preview_shows_the_text(self):
        self.assertIn('Bonjour B', self.received['preview'])

    def test_new_message_is_unread(self):
        self.assertFalse(self.received['read'])

    def test_message_details(self):
        response = self.client_b.get(self.uid_path('message'))
        self.assertEqual(200, response.status)
        self.assertTrue(response.json['isHtml'])
        names = [item['name'] for item in response.json['attachments']]
        self.assertEqual(['café.txt', 'p.pdf'], names)

    def test_html_body_is_sanitized(self):
        response = self.client_b.get(self.uid_path('message/html'))
        self.assertEqual(200, response.status)
        self.assertIn('é€'.encode(), response.body)
        self.assertNotIn(b'alert(1)', response.body)

    def test_html_body_has_a_restrictive_csp(self):
        response = self.client_b.get(self.uid_path('message/html'))
        policy = response.headers['Content-Security-Policy']
        self.assertIn('sandbox', policy)
        self.assertNotIn('script', policy)

    def test_attachment_download(self):
        details = self.client_b.get(self.uid_path('message')).json
        part = details['attachments'][1]['part']
        response = self.client_b.get(self.uid_path('attachment', '&part=' + part))
        self.assertEqual(PDF_CONTENT, response.body)
        self.assertEqual(
            'application/octet-stream', response.headers['Content-Type'])

    def test_there_is_exactly_one_sent_folder(self):
        folders = self.client_a.get('/api/folders').json
        sent = [folder for folder in folders if folder['role'] == 'sent']
        self.assertEqual(1, len(sent), folders)

    def test_sender_gets_a_copy_in_sent_items(self):
        folders = self.client_a.get('/api/folders').json
        sent = [folder for folder in folders if folder['role'] == 'sent']
        copy = find_message(self.client_a, self.subject, sent[0]['path'])
        self.assertIsNotNone(copy)


class HostileHtmlTests(WebTestCase):
    """A message from a foreign server with hostile HTML."""

    @classmethod
    def setUpClass(cls):
        super().setUpClass()
        cls.subject = 'hostile ' + cls.suffix
        message = build_message(
            'x@elsewhere.test', cls.settings.user_b, cls.subject, 'x',
            HOSTILE_HTML)
        deliver_by_smtp(cls.settings, message)
        cls.received = find_message(cls.client_b, cls.subject)

    def html_path(self, extra=''):
        uid = self.received['uid']
        return f'/api/message/html?folder=INBOX&uid={uid}{extra}'

    def test_message_is_received(self):
        self.assertIsNotNone(self.received)

    def test_dangerous_html_is_removed(self):
        html = self.client_b.get(self.html_path()).text.lower()
        for forbidden in FORBIDDEN_IN_SANITIZED_HTML:
            self.assertNotIn(forbidden, html)
        self.assertIn('https://ok.test/x', html)

    def test_remote_images_are_reported(self):
        uid = self.received['uid']
        details = self.client_b.get(f'/api/message?folder=INBOX&uid={uid}').json
        self.assertTrue(details['hasRemoteImages'])

    def test_remote_images_can_be_allowed(self):
        response = self.client_b.get(self.html_path('&images=true'))
        self.assertIn(b'tracker.test/a.png', response.body)


class SearchTests(WebTestCase):
    @classmethod
    def setUpClass(cls):
        super().setUpClass()
        cls.token = 'srch' + cls.suffix
        cls.accent_subject = 'Éà ' + cls.token
        cls.plain_subject = 'plain ' + cls.token

    def test_search_finds_matching_messages(self):
        self.mail_a_to_b(self.plain_subject + ' one')
        self.mail_a_to_b(self.plain_subject + ' two')
        response = self.client_b.get(
            '/api/messages?folder=INBOX&q=' + urllib.parse.quote(self.token))
        self.assertEqual(200, response.status)
        self.assertEqual(2, response.json['total'], response.json)

    def test_search_with_accents(self):
        self.mail_a_to_b(self.accent_subject)
        response = self.client_b.get(
            '/api/messages?folder=INBOX&q=' + urllib.parse.quote('Éà'))
        self.assertEqual(200, response.status)
        self.assertGreaterEqual(response.json['total'], 1, response.json)


class OrganizeTests(WebTestCase):
    def test_flagged_filter(self):
        message = self.mail_a_to_b('flag ' + self.suffix)
        response = self.client_b.post('/api/messages/flag', {
            'folder': 'INBOX',
            'uids': [message['uid']],
            'flag': 'flagged',
            'set': True,
        })
        self.assertEqual(200, response.status)
        listing = self.client_b.get('/api/messages?folder=INBOX&filter=flagged')
        self.assertEqual(200, listing.status)
        self.assertGreaterEqual(listing.json['total'], 1, listing.json)

    def test_create_folder(self):
        name = 'Projects ' + self.suffix
        response = self.client_b.post('/api/folders', {'parent': None, 'name': name})
        self.assertEqual(200, response.status, response)
        folders = self.client_b.get('/api/folders').json
        self.assertTrue(any(name in folder['path'] for folder in folders), folders)

    def test_move_to_trash(self):
        subject = 'trash ' + self.suffix
        message = self.mail_a_to_b(subject)
        response = self.client_b.post('/api/messages/move', {
            'folder': 'INBOX',
            'uids': [message['uid']],
            'target': '@trash',
        })
        self.assertEqual(200, response.status, response)
        folders = self.client_b.get('/api/folders').json
        trash = [folder for folder in folders if folder['role'] == 'trash'][0]
        self.assertIsNotNone(find_message(self.client_b, subject, trash['path']))

    def test_inbox_cannot_be_deleted(self):
        response = self.client_b.post('/api/folders/delete', {'path': 'INBOX'})
        self.assertEqual(400, response.status, response)


class DraftTests(WebTestCase):
    def save_draft(self, subject, recipient='', replaces=None):
        fields = {'to': recipient, 'subject': subject, 'html': 'x'}
        if replaces is not None:
            fields['draft'] = replaces
        response = self.client_a.post_form('/api/draft', fields)
        self.assertEqual(200, response.status, response)
        return response.json

    def draft_uids(self, folder):
        return [item['uid'] for item in list_messages(self.client_a, folder)['messages']]

    def test_draft_is_saved(self):
        draft = self.save_draft('draft saved ' + self.suffix)
        self.assertTrue(draft['uid'])

    def test_saving_again_replaces_the_draft(self):
        first = self.save_draft('draft old ' + self.suffix)
        second = self.save_draft(
            'draft new ' + self.suffix, self.settings.user_b, first['uid'])
        subjects = [
            item['subject']
            for item in list_messages(self.client_a, first['folder'])['messages']
        ]
        self.assertNotIn('draft old ' + self.suffix, subjects)
        self.assertIn('draft new ' + self.suffix, subjects)
        self.assertNotIn(first['uid'], self.draft_uids(second['folder']))

    def test_sending_removes_the_draft(self):
        subject = 'draft sent ' + self.suffix
        draft = self.save_draft(subject, self.settings.user_b)
        response = self.send_mail(
            self.client_a, self.settings.user_b, subject, 'y',
            extra_fields={'draft': draft['uid']})
        self.assertEqual(200, response.status, response)
        subjects = [
            item['subject']
            for item in list_messages(self.client_a, draft['folder'])['messages']
        ]
        self.assertNotIn(subject, subjects)

    def test_invalid_recipient_is_rejected(self):
        response = self.send_mail(self.client_a, 'not an address', 's', 'y')
        self.assertEqual(400, response.status, response)
        self.assertEqual('badAddress', response.json['error'])


class CalendarTests(WebTestCase):
    RANGE = '/api/events?from=2027-03-01T00:00:00Z&to=2027-05-01T00:00:00Z'

    def weekly_event(self, title, guests=()):
        return {
            'title': title,
            'location': 'Room 1',
            'description': 'Agenda, item;\nline 2',
            'start': '2027-03-22T10:00:00',
            'end': '2027-03-22T11:00:00',
            'timeZone': 'Europe/Paris',
            'recurrence': {
                'frequency': 'weekly',
                'interval': 1,
                'days': [1],
                'count': 4,
            },
            'guests': [
                {'name': '', 'email': email, 'status': 'needs-action'}
                for email in guests
            ],
            'reminder': 15,
        }

    def create_event(self, title, guests=(), notify=False):
        event = self.weekly_event(title, guests)
        response = self.client_a.post('/api/event', {'event': event, 'notify': notify})
        self.assertEqual(200, response.status, response)
        return response.json['id'], event

    def occurrences(self, client, event_id):
        listing = client.get(self.RANGE).json
        return [item for item in listing if item['id'] == event_id]

    def test_recurrence_expands_to_occurrences(self):
        event_id, _ = self.create_event('Weekly A ' + self.suffix)
        starts = [item['start'] for item in self.occurrences(self.client_a, event_id)]
        self.assertEqual([
            '2027-03-22T09:00:00Z',
            '2027-03-29T08:00:00Z',
            '2027-04-05T08:00:00Z',
            '2027-04-12T08:00:00Z',
        ], starts)

    def test_delete_one_occurrence(self):
        event_id, _ = self.create_event('Weekly B ' + self.suffix)
        response = self.client_a.post('/api/event/delete', {
            'id': event_id,
            'event': None,
            'notify': False,
            'occurrence': '2027-04-05T10:00:00',
        })
        self.assertEqual(200, response.status, response)
        self.assertEqual(3, len(self.occurrences(self.client_a, event_id)))

    def test_event_is_read_back_unchanged(self):
        event_id, event = self.create_event('Weekly C ' + self.suffix)
        read = self.client_a.get('/api/event?id=' + event_id).json
        self.assertEqual(event['description'], read['description'])
        self.assertEqual(15, read['reminder'])
        self.assertEqual([1], read['recurrence']['days'])
        self.assertEqual('Europe/Paris', read['timeZone'])

    def test_moved_occurrence(self):
        event_id, _ = self.create_event('Weekly D ' + self.suffix)
        moved_title = 'Moved ' + self.suffix
        event = self.client_a.get('/api/event?id=' + event_id).json
        event['changes'].append({
            'original': '2027-04-12T10:00:00',
            'deleted': False,
            'title': moved_title,
            'start': '2027-04-13T15:00:00',
            'end': '2027-04-13T16:30:00',
        })
        response = self.client_a.post(
            '/api/event', {'id': event_id, 'event': event, 'notify': False})
        self.assertEqual(200, response.status, response)
        moved = [
            item for item in self.occurrences(self.client_a, event_id)
            if item['title'] == moved_title
        ]
        self.assertEqual(1, len(moved))
        self.assertEqual('2027-04-13T13:00:00Z', moved[0]['start'])

    def test_all_day_event_and_exclusive_end(self):
        response = self.client_a.post('/api/event', {
            'event': {
                'title': 'Leave ' + self.suffix,
                'start': '2027-04-05T00:00:00',
                'end': '2027-04-08T00:00:00',
                'allDay': True,
            },
            'notify': False,
        })
        event_id = response.json['id']
        last_day = self.client_a.get(
            '/api/events?from=2027-04-07T00:00:00Z&to=2027-04-08T00:00:00Z').json
        self.assertTrue(
            any(item['id'] == event_id and item['allDay'] for item in last_day),
            last_day)
        after = self.client_a.get(
            '/api/events?from=2027-04-08T00:00:00Z&to=2027-04-09T00:00:00Z').json
        self.assertFalse(any(item['id'] == event_id for item in after), after)

    def test_end_before_start_is_rejected(self):
        response = self.client_a.post('/api/event', {
            'event': {
                'title': 'x',
                'start': '2027-04-05T00:00:00',
                'end': '2027-04-01T00:00:00',
            },
            'notify': False,
        })
        self.assertEqual(400, response.status, response)

    def invite_b(self, title):
        event_id, _ = self.create_event(title, [self.settings.user_b], notify=True)
        invitation = find_message(self.client_b, title)
        return event_id, invitation

    def test_invitation_is_received(self):
        _, invitation = self.invite_b('Invite A ' + self.suffix)
        self.assertIsNotNone(invitation)
        self.assertTrue(invitation['invitation'], invitation)

    def test_invitation_details(self):
        _, invitation = self.invite_b('Invite B ' + self.suffix)
        uid = invitation['uid']
        details = self.client_b.get(f'/api/message?folder=INBOX&uid={uid}').json
        self.assertEqual('REQUEST', details['invitation']['method'])
        self.assertEqual('needs-action', details['invitation']['myStatus'])

    def test_accepting_adds_the_event_to_the_calendar(self):
        title = 'Invite C ' + self.suffix
        _, invitation = self.invite_b(title)
        response = self.client_b.post('/api/event/answer', {
            'folder': 'INBOX',
            'uid': invitation['uid'],
            'status': 'accepted',
        })
        self.assertEqual(200, response.status, response)
        listing = self.client_b.get(self.RANGE).json
        mine = [item for item in listing if item['title'] == title]
        self.assertEqual(4, len(mine), listing)

    def test_reply_updates_the_guest_status(self):
        title = 'Invite D ' + self.suffix
        event_id, invitation = self.invite_b(title)
        self.client_b.post('/api/event/answer', {
            'folder': 'INBOX',
            'uid': invitation['uid'],
            'status': 'accepted',
        })
        reply = find_message(self.client_a, title, exact=False)
        self.assertIsNotNone(reply, 'The organizer did not receive a reply')
        response = self.client_a.post('/api/event/answer', {
            'folder': 'INBOX',
            'uid': reply['uid'],
            'status': 'x',
        })
        self.assertEqual(200, response.status, response)
        event = self.client_a.get('/api/event?id=' + event_id).json
        self.assertEqual('accepted', event['guests'][0]['status'], event)


class ContactTests(WebTestCase):
    def contact(self):
        return {
            'firstName': 'Zoé',
            'lastName': 'Dupont; fils ' + self.suffix,
            'company': 'ACME, SA',
            'emails': ['zoe@acme.test', 'z@x.test'],
            'mobile': '+33600000000',
            'street': '1 rue\nBât. B',
            'city': 'Paris',
            'postalCode': '75001',
            'note': 'a\\b',
        }

    def create_contact(self):
        response = self.client_a.post('/api/contacts', self.contact())
        self.assertEqual(200, response.status, response)
        return response.json['id']

    def find_contact(self, contact_id):
        contacts = self.client_a.get('/api/contacts').json
        return [item for item in contacts if item['id'] == contact_id]

    def test_contact_is_read_back_unchanged(self):
        contact_id = self.create_contact()
        stored = self.find_contact(contact_id)[0]
        for key, value in self.contact().items():
            self.assertEqual(value, stored[key], key)

    def test_contact_update(self):
        contact_id = self.create_contact()
        stored = self.find_contact(contact_id)[0]
        self.client_a.post('/api/contacts', {**stored, 'lastName': 'Martin'})
        matches = self.find_contact(contact_id)
        self.assertEqual(1, len(matches))
        self.assertEqual('Martin', matches[0]['lastName'])

    def test_contact_delete(self):
        contact_id = self.create_contact()
        stored = self.find_contact(contact_id)[0]
        self.client_a.post('/api/contacts/delete', stored)
        self.assertEqual([], self.find_contact(contact_id))


if __name__ == '__main__':
    unittest.main()
