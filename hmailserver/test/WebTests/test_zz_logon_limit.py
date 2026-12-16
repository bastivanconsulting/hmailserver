# Copyright (c) 2026 Bastivan Consulting SAS.
"""Logon rate limiting. This file must run last (hence the zz in its name).

Repeated failed logons block the client address for 15 minutes, so every
other test that logs on would fail afterwards. Run it on its own, after the
other suites, and wait before running the suites again.
"""

import unittest

from web_client import Settings, WebClient

FAILED_LOGONS = 12


class LogonLimitTests(unittest.TestCase):
    def test_repeated_failed_logons_are_throttled(self):
        settings = Settings.from_environment()
        domain = settings.user_a.split('@', 1)[1]
        client = WebClient(settings.base_url)
        response = None
        for index in range(FAILED_LOGONS):
            response = client.logon(f'nobody{index}@{domain}', 'wrong-password')
        self.assertEqual(429, response.status, response)


if __name__ == '__main__':
    unittest.main()
