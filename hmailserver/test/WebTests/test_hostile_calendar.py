# Copyright (c) 2026 Bastivan Consulting SAS.
"""Invitations of other programs: broken, hostile, and about single occurrences."""

import unittest

from web_client import WebTestCase, build_message, deliver_by_smtp, find_message

ORGANIZER = 'organizer@elsewhere.test'
CUSTOM_ZONE = '''BEGIN:VTIMEZONE
TZID:Our own zone
BEGIN:STANDARD
DTSTART:16011028T030000
TZOFFSETFROM:+0200
TZOFFSETTO:+0100
RRULE:FREQ=YEARLY;BYDAY=-1SU;BYMONTH=10
END:STANDARD
BEGIN:DAYLIGHT
DTSTART:16010325T020000
TZOFFSETFROM:+0100
TZOFFSETTO:+0200
RRULE:FREQ=YEARLY;BYDAY=-1SU;BYMONTH=3
END:DAYLIGHT
END:VTIMEZONE
'''


class InvitationTestCase(WebTestCase):
    def invite(self, name, properties, method='REQUEST', zone=''):
        """Deliver an invitation to user B, and return its summary."""
        subject = f'{name} {self.suffix}'
        calendar = (
            f'BEGIN:VCALENDAR\nVERSION:2.0\nPRODID:-//test//test//EN\n'
            f'METHOD:{method}\n{zone}BEGIN:VEVENT\nDTSTAMP:20270101T000000Z\n'
            f'SUMMARY:{subject}\nORGANIZER:mailto:{ORGANIZER}\n'
            f'ATTENDEE;PARTSTAT=NEEDS-ACTION:mailto:{self.settings.user_b}\n'
            f'{properties}\nEND:VEVENT\nEND:VCALENDAR\n')
        message = build_message(
            ORGANIZER, self.settings.user_b, subject, 'Invitation')
        message.add_alternative(
            calendar.replace('\n', '\r\n').encode(), maintype='text',
            subtype='calendar', params={'method': method, 'charset': 'utf-8'})
        deliver_by_smtp(self.settings, message)
        summary = find_message(self.client_b, subject)
        self.assertIsNotNone(summary, 'Message did not arrive: ' + subject)
        return summary

    def read(self, summary):
        return self.client_b.get(
            f'/api/message?folder=INBOX&uid={summary["uid"]}')

    def accept(self, summary):
        return self.client_b.post('/api/event/answer', {
            'folder': 'INBOX', 'uid': summary['uid'], 'status': 'accepted'})

    def events(self, first, last):
        response = self.client_b.get(
            f'/api/events?from={first}T00:00:00Z&to={last}T00:00:00Z')
        self.assertEqual(200, response.status, response)
        return [event for event in response.json if self.suffix in event['title']]


class BrokenInvitationTests(InvitationTestCase):
    """A message from anyone must not block the mailbox or the calendar."""

    def test_time_zone_with_a_name_of_its_own(self):
        summary = self.invite(
            'custom zone',
            f'UID:zone-{self.suffix}\nDTSTART;TZID=Our own zone:20270705T100000\n'
            'DTEND;TZID=Our own zone:20270705T110000', zone=CUSTOM_ZONE)
        self.assertEqual(200, self.accept(summary).status)
        events = self.events('2027-07-05', '2027-07-06')
        self.assertIn('2027-07-05T08:00:00Z', [event['start'] for event in events])

    def test_unknown_time_zone_can_be_read(self):
        summary = self.invite(
            'unknown zone', f'UID:unknown-{self.suffix}\n'
            'DTSTART;TZID=Nowhere:20270705T100000\nDTEND;TZID=Nowhere:20270705T110000')
        self.assertEqual(200, self.read(summary).status)

    def test_endless_duration_can_be_read(self):
        summary = self.invite(
            'duration', f'UID:duration-{self.suffix}\n'
            'DTSTART:20270705T100000Z\nDURATION:P9999999D')
        self.assertEqual(200, self.read(summary).status)

    def test_impossible_rules_do_not_break_the_calendar(self):
        rules = ('FREQ=YEARLY;BYMONTH=2;BYMONTHDAY=30', 'FREQ=MONTHLY;BYDAY=20MO')
        for index, rule in enumerate(rules):
            with self.subTest(rule=rule):
                summary = self.invite(
                    f'rule {index}', f'UID:rule-{index}-{self.suffix}\n'
                    f'DTSTART:20270705T100000Z\nDTEND:20270705T110000Z\nRRULE:{rule}')
                self.assertIn(self.accept(summary).status, (200, 400))
                self.events('2027-07-01', '2027-07-30')

    def test_event_of_ten_thousand_years(self):
        summary = self.invite(
            'long', f'UID:long-{self.suffix}\n'
            'DTSTART:00010101T100000Z\nDTEND:99991231T110000Z')
        self.assertIn(self.accept(summary).status, (400, 404))
        self.events('2027-07-01', '2027-07-30')


class OccurrenceTests(InvitationTestCase):
    """A message about one occurrence must not touch the others."""

    def test_moved_and_cancelled_occurrences(self):
        uid = f'UID:series-{self.suffix}'
        self.accept(self.invite(
            'series', f'{uid}\nDTSTART;TZID=Europe/Paris:20271004T100000\n'
            'DTEND;TZID=Europe/Paris:20271004T110000\nRRULE:FREQ=WEEKLY;COUNT=4'))
        self.assertEqual(4, len(self.events('2027-10-01', '2027-11-15')))

        self.accept(self.invite(
            'moved', f'{uid}\nRECURRENCE-ID;TZID=Europe/Paris:20271011T100000\n'
            'DTSTART;TZID=Europe/Paris:20271012T150000\n'
            'DTEND;TZID=Europe/Paris:20271012T160000'))
        events = self.events('2027-10-01', '2027-11-15')
        self.assertEqual(4, len(events))
        self.assertIn('2027-10-12T13:00:00Z', [event['start'] for event in events])

        self.accept(self.invite(
            'cancelled', f'{uid}\nRECURRENCE-ID:20271018T080000Z\n'
            'DTSTART:20271018T080000Z\nDTEND:20271018T090000Z', method='CANCEL'))
        starts = [event['start'] for event in self.events('2027-10-01', '2027-11-15')]
        self.assertEqual(3, len(starts))
        self.assertNotIn('2027-10-18T08:00:00Z', starts)

    def test_end_of_repetition_does_not_move_when_saved(self):
        event = {
            'title': f'until {self.suffix}',
            'start': '2027-12-10T22:30:00',
            'end': '2027-12-10T23:00:00',
            'timeZone': 'Europe/Paris',
            'recurrence': {
                'frequency': 'daily', 'interval': 1, 'until': '2027-12-15T23:59:59'},
        }
        identifier = self.client_b.post(
            '/api/event', {'event': event, 'notify': False}).json['id']
        for _ in range(3):
            stored = self.client_b.get('/api/event?id=' + identifier).json
            self.assertEqual('2027-12-15T23:59:59', stored['recurrence']['until'])
            self.assertEqual(6, len(self.events('2027-12-01', '2027-12-31')))
            self.client_b.post('/api/event', {
                'id': identifier, 'event': stored, 'notify': False})


class UnfinishedDraftTests(WebTestCase):
    def test_draft_keeps_everything_but_the_unfinished_address(self):
        draft = self.client_b.post_form('/api/draft', {
            'to': '"Doe, J" <j@elsewhere.test>, Joh',
            'bcc': 'Hidden <h@elsewhere.test>',
            'subject': 'draft ' + self.suffix,
            'html': 'x',
            'inReplyTo': '<abc@elsewhere.test>',
        }, [('a.txt', 'text/plain', b'content')])
        self.assertEqual(200, draft.status, draft)
        self.assertEqual(['a.txt'], [file['name'] for file in draft.json['attachments']])

        message = self.client_b.get(
            f'/api/message?folder={draft.json["folder"]}&uid={draft.json["uid"]}').json
        self.assertEqual(
            [{'name': 'Doe, J', 'email': 'j@elsewhere.test'}], message['to'])
        self.assertEqual(
            [{'name': 'Hidden', 'email': 'h@elsewhere.test'}], message['bcc'])
        self.assertIn('abc@elsewhere.test', message['inReplyTo'])


if __name__ == '__main__':
    unittest.main()
