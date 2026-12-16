# Copyright (c) 2026 Bastivan Consulting SAS.
"""WBXML codec and a simulated ActiveSync device for the hMailWeb tests.

The WBXML code tables are not duplicated here: they are read from the server
source (source/Web/hMailWeb/ActiveSync/Wbxml.cs), so the tests always use the
same tag numbers as the server.
"""

import base64
import functools
import http.client
import re
import urllib.parse
from pathlib import Path

WBXML_SOURCE = Path('source/Web/hMailWeb/ActiveSync/Wbxml.cs')

# WBXML version 1.3, public identifier 1 (unknown), charset UTF-8, no string table.
WBXML_HEADER = b'\x03\x01\x6a\x00'

TOKEN_SWITCH_PAGE = 0x00
TOKEN_END = 0x01
TOKEN_INLINE_STRING = 0x03
TOKEN_OPAQUE = 0xC3
FLAG_HAS_CONTENT = 0x40
TAG_MASK = 0x3F

AIRSYNC = 'AirSync:'
AIRSYNC_BASE = 'AirSyncBase:'
CALENDAR = 'Calendar:'
COMPOSE_MAIL = 'ComposeMail:'
CONTACTS = 'Contacts:'
EMAIL = 'Email:'
FOLDER_HIERARCHY = 'FolderHierarchy:'
ITEM_OPERATIONS = 'ItemOperations:'
MEETING_RESPONSE = 'MeetingResponse:'
MOVE = 'Move:'
PING = 'Ping:'
PROVISION = 'Provision:'
SEARCH = 'Search:'
SETTINGS = 'Settings:'

_TABLE_ENTRY = re.compile(r'\[(\d+)\] = \("(\w+)", "([^"]+)"\)')


def find_wbxml_source():
    """Locate Wbxml.cs by walking up from this file to the repository root."""
    for parent in Path(__file__).resolve().parents:
        candidate = parent / WBXML_SOURCE
        if candidate.is_file():
            return candidate
    raise FileNotFoundError(f'{WBXML_SOURCE} not found above {__file__}')


@functools.lru_cache(maxsize=1)
def code_tables():
    """Return (names, codes): (page, token) -> 'Page:Tag' and the reverse."""
    source = find_wbxml_source().read_text(encoding='utf-8')
    names = {}
    codes = {}
    for page, page_name, tags in _TABLE_ENTRY.findall(source):
        tokens = tags.split()
        for token, tag in zip(tokens[::2], tokens[1::2]):
            qualified = f'{page_name}:{tag}'
            key = (int(page), int(token, 16))
            names[key] = qualified
            codes[qualified] = key
    return names, codes


def encode_multibyte_integer(value):
    result = [value & 0x7F]
    value >>= 7
    while value:
        result.insert(0, (value & 0x7F) | 0x80)
        value >>= 7
    return bytes(result)


def encode(tree):
    """Encode a nested list into WBXML.

    A node is [name, child, child, ...] where name is 'Page:Tag' and a child is
    another node, a string or int (inline text) or bytes (opaque data).
    """
    codes = code_tables()[1]
    output = bytearray(WBXML_HEADER)
    current_page = [0]

    def write(node):
        page, token = codes[node[0]]
        children = node[1:]
        if page != current_page[0]:
            output.extend([TOKEN_SWITCH_PAGE, page])
            current_page[0] = page
        if not children:
            output.append(token)
            return
        output.append(token | FLAG_HAS_CONTENT)
        for child in children:
            if isinstance(child, (list, tuple)):
                write(child)
            elif isinstance(child, bytes):
                output.append(TOKEN_OPAQUE)
                output.extend(encode_multibyte_integer(len(child)))
                output.extend(child)
            else:
                output.append(TOKEN_INLINE_STRING)
                output.extend(str(child).encode())
                output.append(0)
        output.append(TOKEN_END)

    write(tree)
    return bytes(output)


class Element(list):
    """A decoded WBXML element: a list of child elements with a text value."""

    def __init__(self, name):
        super().__init__()
        self.name = name
        self.value = ''

    @property
    def local_name(self):
        return self.name.split(':')[1]

    def child(self, *path):
        """Follow a path of local tag names; return the element or None."""
        element = self
        for name in path:
            element = next(
                (item for item in element if item.local_name == name), None)
            if element is None:
                return None
        return element

    def value_of(self, *path):
        element = self.child(*path)
        return None if element is None else element.value

    def descendants(self, name):
        """All children and nested children with the given local tag name."""
        found = [item for item in self if item.local_name == name]
        for item in self:
            found.extend(item.descendants(name))
        return found


def read_multibyte_integer(data, position):
    value = 0
    while True:
        byte = data[position]
        position += 1
        value = (value << 7) | (byte & 0x7F)
        if byte < 0x80:
            return value, position


def decode(data):
    """Decode WBXML into an Element tree and return the root element."""
    names = code_tables()[0]
    position = len(WBXML_HEADER)
    page = 0
    stack = []
    root = None
    while position < len(data):
        token = data[position]
        position += 1
        if token == TOKEN_SWITCH_PAGE:
            page = data[position]
            position += 1
        elif token == TOKEN_END:
            stack.pop()
            if not stack:
                return root
        elif token == TOKEN_INLINE_STRING:
            end = data.index(0, position)
            stack[-1].value += data[position:end].decode()
            position = end + 1
        elif token == TOKEN_OPAQUE:
            length, position = read_multibyte_integer(data, position)
            stack[-1].value = data[position:position + length]
            position += length
        else:
            element = Element(names[page, token & TAG_MASK])
            if stack:
                stack[-1].append(element)
            if root is None:
                root = element
            if token & FLAG_HAS_CONTENT:
                stack.append(element)
            elif not stack:
                return root
    return None


class ActiveSyncDevice:
    """A simulated phone that speaks ActiveSync 14.1 over HTTP with Basic auth."""

    PROTOCOL_VERSION = '14.1'

    def __init__(self, settings, user, password, device_id, device_type='iPhone'):
        credentials = base64.b64encode(f'{user}:{password}'.encode()).decode()
        self._authorization = 'Basic ' + credentials
        self._settings = settings
        self.user = user
        self.device_id = device_id
        self.device_type = device_type
        self.sync_keys = {}
        self.last_status = None
        self.last_headers = None
        self.last_body = b''

    def send(self, command, body=None, method='POST', raw=None, timeout=90,
             query=None):
        """Send a command. body is a node tree, raw is a ready-made payload.

        Returns the decoded response, or None when there is no WBXML response
        (empty body or an HTTP status other than 200). The raw outcome is kept
        in last_status, last_headers and last_body.
        """
        if query is None:
            query = urllib.parse.urlencode({
                'Cmd': command,
                'User': self.user,
                'DeviceId': self.device_id,
                'DeviceType': self.device_type,
            }, safe='@')
        if raw is not None:
            payload = raw
        elif body:
            payload = encode(body)
        else:
            payload = b''
        headers = {
            'Authorization': self._authorization,
            'MS-ASProtocolVersion': self.PROTOCOL_VERSION,
            'Content-Type': 'application/vnd.ms-sync.wbxml',
        }
        if self._settings.use_tls:
            connection = http.client.HTTPSConnection(
                self._settings.host, self._settings.port, timeout=timeout)
        else:
            connection = http.client.HTTPConnection(
                self._settings.host, self._settings.port, timeout=timeout)
        try:
            connection.request(
                method, '/Microsoft-Server-ActiveSync?' + query, payload, headers)
            response = connection.getresponse()
            self.last_body = response.read()
            self.last_headers = response.headers
            self.last_status = response.status
        finally:
            connection.close()
        if self.last_body and self.last_status == 200:
            return decode(self.last_body)
        return None

    def provision(self):
        return self.send('Provision', [
            PROVISION + 'Provision',
            [PROVISION + 'Policies',
             [PROVISION + 'Policy',
              [PROVISION + 'PolicyType', 'MS-EAS-Provisioning-WBXML']]],
        ])

    def folder_sync(self, key='0'):
        return self.send('FolderSync', [
            FOLDER_HIERARCHY + 'FolderSync',
            [FOLDER_HIERARCHY + 'SyncKey', key],
        ])

    def sync(self, folder, commands=None, window=50, key=None, filter_type=0,
             options=(), extra=()):
        """Run one Sync round for a folder and remember the returned key.

        Returns the Collection element, the whole response when it has no
        Collection, or None when the server sent no content.
        """
        collection = [
            AIRSYNC + 'Collection',
            [AIRSYNC + 'SyncKey', key or self.sync_keys.get(folder, '0')],
            [AIRSYNC + 'CollectionId', folder],
            [AIRSYNC + 'DeletesAsMoves', 1],
            [AIRSYNC + 'GetChanges', 1],
            [AIRSYNC + 'WindowSize', window],
            [AIRSYNC + 'Options',
             [AIRSYNC + 'FilterType', filter_type],
             [AIRSYNC_BASE + 'BodyPreference',
              [AIRSYNC_BASE + 'Type', 2],
              [AIRSYNC_BASE + 'TruncationSize', 200000]],
             [AIRSYNC_BASE + 'BodyPreference', [AIRSYNC_BASE + 'Type', 1]],
             *options],
        ]
        if commands:
            collection.append([AIRSYNC + 'Commands', *commands])
        response = self.send('Sync', [
            AIRSYNC + 'Sync',
            [AIRSYNC + 'Collections', collection],
            *extra,
        ])
        if response is None:
            return None
        result = response.child('Collections', 'Collection')
        if result is None:
            return response
        if result.value_of('Status') == '1':
            self.sync_keys[folder] = result.value_of('SyncKey')
        return result

    def full_sync(self, folder, **kwargs):
        """Download a whole folder from scratch.

        Returns {server id: ApplicationData element}.
        """
        self.sync_keys[folder] = '0'
        self.sync(folder)
        items = {}
        while True:
            collection = self.sync(folder, **kwargs)
            if collection is None:
                return items
            for command in collection.child('Commands') or []:
                items[command.value_of('ServerId')] = command.child('ApplicationData')
            if collection.child('MoreAvailable') is None:
                return items
