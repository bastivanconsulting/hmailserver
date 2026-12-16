# Copyright (c) 2026 Bastivan Consulting SAS.
"""HTTP client and helpers shared by the hMailWeb test suites.

The suites talk to a running hMailWeb instance and need two mailbox accounts
that exist on the server behind it. Everything is configured through
environment variables, see README.md.
"""

import http.cookiejar
import json
import os
import smtplib
import time
import unittest
import urllib.error
import urllib.parse
import urllib.request
import uuid
from dataclasses import dataclass
from email.message import EmailMessage

DEFAULT_URL = 'http://127.0.0.1:8085'
DEFAULT_SMTP_PORT = 25
REQUIRED_VARIABLES = (
    'WEBTEST_USER_A',
    'WEBTEST_PASSWORD_A',
    'WEBTEST_USER_B',
    'WEBTEST_PASSWORD_B',
)


class ConfigurationError(RuntimeError):
    """Raised when a required environment variable is missing."""


@dataclass(frozen=True)
class Settings:
    """Test configuration, read from the environment."""

    base_url: str
    host: str
    port: int
    use_tls: bool
    user_a: str
    password_a: str
    user_b: str
    password_b: str
    smtp_port: int

    @staticmethod
    def from_environment():
        missing = [name for name in REQUIRED_VARIABLES if not os.environ.get(name)]
        if missing:
            raise ConfigurationError(
                'Missing environment variables: ' + ', '.join(missing))
        base_url = os.environ.get('WEBTEST_URL', DEFAULT_URL).rstrip('/')
        parsed = urllib.parse.urlparse(base_url)
        use_tls = parsed.scheme == 'https'
        default_port = 443 if use_tls else 80
        return Settings(
            base_url=base_url,
            host=parsed.hostname,
            port=parsed.port or default_port,
            use_tls=use_tls,
            user_a=os.environ['WEBTEST_USER_A'],
            password_a=os.environ['WEBTEST_PASSWORD_A'],
            user_b=os.environ['WEBTEST_USER_B'],
            password_b=os.environ['WEBTEST_PASSWORD_B'],
            smtp_port=int(os.environ.get('WEBTEST_SMTP_PORT', DEFAULT_SMTP_PORT)),
        )


class Response:
    """Status, headers and body of an HTTP response."""

    def __init__(self, status, headers, body):
        self.status = status
        self.headers = headers
        self.body = body

    @property
    def json(self):
        """The body parsed as JSON, or None when the body is empty."""
        if not self.body:
            return None
        return json.loads(self.body)

    @property
    def text(self):
        return self.body.decode('utf-8', errors='replace')

    def __repr__(self):
        return f'<Response {self.status} {self.body[:200]!r}>'


class WebClient:
    """A browser-like client with its own cookie jar (one session)."""

    def __init__(self, base_url, timeout=60):
        self._base_url = base_url
        self._timeout = timeout
        cookies = urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())
        self._opener = urllib.request.build_opener(cookies)

    def request(self, method, path, data=None, headers=None):
        """Send a request. dict/list data is sent as JSON, bytes are sent as is.

        Every request that is not a GET carries the anti-CSRF header unless the
        caller overrides it.
        """
        headers = dict(headers or {})
        if method != 'GET':
            headers.setdefault('X-hMail', '1')
        body = None
        if isinstance(data, bytes):
            body = data
        elif data is not None:
            body = json.dumps(data).encode()
            headers['Content-Type'] = 'application/json'
        request = urllib.request.Request(
            self._base_url + path, body, headers, method=method)
        try:
            raw = self._opener.open(request, timeout=self._timeout)
        except urllib.error.HTTPError as error:
            raw = error
        with raw:
            return Response(raw.status, raw.headers, raw.read())

    def get(self, path):
        return self.request('GET', path)

    def post(self, path, data=None, headers=None):
        return self.request('POST', path, {} if data is None else data, headers)

    def post_form(self, path, fields, files=()):
        """POST a multipart form. files holds (name, content type, bytes)."""
        boundary = uuid.uuid4().hex
        body = b''
        for key, value in fields.items():
            body += (f'--{boundary}\r\n'
                     f'Content-Disposition: form-data; name="{key}"\r\n\r\n'
                     f'{value}\r\n').encode()
        for file_name, content_type, content in files:
            body += (f'--{boundary}\r\n'
                     f'Content-Disposition: form-data; name="file"; '
                     f'filename="{file_name}"\r\n'
                     f'Content-Type: {content_type}\r\n\r\n').encode()
            body += content + b'\r\n'
        body += f'--{boundary}--\r\n'.encode()
        content_type = 'multipart/form-data; boundary=' + boundary
        return self.request('POST', path, body, {'Content-Type': content_type})

    def logon(self, user, password, headers=None):
        return self.post('/api/logon', {'user': user, 'password': password}, headers)


def unique_suffix(length=6):
    """A short random token that makes subjects and titles unique per run."""
    return uuid.uuid4().hex[:length]


def list_messages(client, folder='INBOX', query=None, extra=''):
    """List a folder (optionally filtered by a search text) and return the JSON."""
    path = '/api/messages?folder=' + urllib.parse.quote(folder) + '&take=100'
    if query is not None:
        path += '&q=' + urllib.parse.quote(query)
    return client.get(path + extra).json


def find_message(client, subject, folder='INBOX', attempts=20, delay=0.5,
                 exact=True):
    """Wait for a message and return its summary, or None if it never shows up.

    With exact=True the subject must equal the given text. With exact=False any
    message whose subject contains the text but differs from it is accepted,
    which is how replies ("Prefix: original subject") are found.
    """
    for _ in range(attempts):
        listing = list_messages(client, folder, query=subject)
        for message in (listing or {}).get('messages', []):
            candidate = message['subject']
            if exact and candidate == subject:
                return message
            if not exact and subject in candidate and candidate != subject:
                return message
        time.sleep(delay)
    return None


def deliver_by_smtp(settings, message):
    """Hand a message to the receiving SMTP port, as a foreign server would."""
    with smtplib.SMTP(settings.host, settings.smtp_port) as connection:
        connection.send_message(message)


def build_message(sender, recipient, subject, text, html=None):
    message = EmailMessage()
    message['Subject'] = subject
    message['From'] = sender
    message['To'] = recipient
    message.set_content(text)
    if html is not None:
        message.add_alternative(html, subtype='html')
    return message


class WebTestCase(unittest.TestCase):
    """Base class: reads the settings and logs both test users on once."""

    settings = None
    client_a = None
    client_b = None
    suffix = ''

    @classmethod
    def setUpClass(cls):
        cls.settings = Settings.from_environment()
        cls.suffix = unique_suffix()
        cls.client_a = cls.logged_on_client(
            cls.settings.user_a, cls.settings.password_a)
        cls.client_b = cls.logged_on_client(
            cls.settings.user_b, cls.settings.password_b)

    @classmethod
    def logged_on_client(cls, user, password):
        client = WebClient(cls.settings.base_url)
        response = client.logon(user, password)
        if response.status != 200:
            raise AssertionError(f'Logon of {user} failed: {response}')
        return client

    def anonymous_client(self):
        return WebClient(self.settings.base_url)

    def send_mail(self, client, recipient, subject, html='<p>x</p>', files=(),
                  extra_fields=None):
        fields = {'to': recipient, 'subject': subject, 'html': html}
        fields.update(extra_fields or {})
        return client.post_form('/api/send', fields, files)

    def mail_a_to_b(self, subject, html='<p>x</p>', files=()):
        """Send a mail from A to B through the web API and wait for it in B."""
        response = self.send_mail(
            self.client_a, self.settings.user_b, subject, html, files)
        self.assertEqual(200, response.status, response)
        message = find_message(self.client_b, subject)
        self.assertIsNotNone(message, 'Message did not arrive: ' + subject)
        return message
