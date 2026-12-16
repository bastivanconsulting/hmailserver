# hMailWeb tests

Black-box tests of a running hMailWeb instance, written with Python's
`unittest` (standard library only, Python 3.9 or later).

| File | Content |
| --- | --- |
| `web_client.py` | HTTP client, settings and helpers shared by the tests |
| `activesync_client.py` | WBXML codec and a simulated ActiveSync phone |
| `test_web.py` | Web API: session, mail, calendar, contacts |
| `test_activesync.py` | ActiveSync: mail, calendar, contacts, Ping, protocol |
| `test_hostile_calendar.py` | Broken and partial invitations, unfinished drafts |
| `test_zz_logon_limit.py` | Logon rate limiting (see below) |

The WBXML tables are read from `source/Web/hMailWeb/ActiveSync/Wbxml.cs`, found
by walking up from this folder to the repository root.

## Warning: test data

The tests send mail, create and delete events, contacts and folders in the two
accounts you give them, and leave messages behind. **Never use real accounts.**
Use two dedicated test mailboxes on a test server.

ActiveSync must be enabled on the server under test (`hMail:EnableActiveSync`),
otherwise `test_activesync.py` fails.

## Configuration

Settings come from environment variables. There is no default for the accounts
and nothing is stored in the files.

| Variable | Meaning | Default |
| --- | --- | --- |
| `WEBTEST_URL` | Base URL of hMailWeb | `http://127.0.0.1:8085` |
| `WEBTEST_USER_A` | Full address of test account A | none (required) |
| `WEBTEST_PASSWORD_A` | Password of account A | none (required) |
| `WEBTEST_USER_B` | Full address of test account B | none (required) |
| `WEBTEST_PASSWORD_B` | Password of account B | none (required) |
| `WEBTEST_SMTP_PORT` | Port of the server's receiving SMTP, used to deliver mail from a foreign sender | `25` |

The SMTP host is the host of `WEBTEST_URL`.

## Running

Run from this folder:

```
python -m unittest test_web test_activesync test_hostile_calendar -v
```

Tests use unique suffixes in subjects and titles, and compare by returned ids,
so leftovers from earlier runs do not matter.

## The logon-limit test runs last

`test_zz_logon_limit.py` makes repeated failed logons until the server answers
429. That blocks the client address **for 15 minutes**, and no other test can
log on during that time. Run it on its own, after the other files:

```
python -m unittest test_zz_logon_limit -v
```

`python -m unittest discover -s .` also works, because the file name sorts last,
but wait 15 minutes (or restart the server) before running the suites again.
