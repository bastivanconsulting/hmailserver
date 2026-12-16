---
title: "IP and DNS check"
slug: reference_servercheck
parent: book_configuration
index: 0
is_book: false
---

## Overview

Shows what other mail servers see. The checks are made when the server starts, and then every six hours. New problems are also written to the application log. Nothing is changed.

| Check | What is checked |
|---|---|
| Public IP address | The public IPv4 address, and whether the server has it itself or is behind a router. |
| Blacklists | Whether the address is in one of the lists. |
| Reverse DNS (PTR) | Whether the address has a name which points back to it. |
| MX | Whether the domain has an MX record, and whether it points to this server. |
| SPF | Whether the domain has exactly one valid SPF record which allows this server. |
| DKIM | Whether the published key is the one which the server signs with. |

A question mark means that a check could not be made. It does not mean that everything is fine.

## Settings

### Public IP address

Empty by default. The server then asks `https://checkip.amazonaws.com`, which only sees the address of the server. Enter the address if outgoing mail uses another one, or if you do not want to use the service. Another service can be set with the COM property `Diagnostics.ServerCheckIPService`.

### Blacklists

Each list is first asked about 127.0.0.2, which all lists contain. A list which does not answer correctly is shown as unavailable rather than as clean. Spamhaus and others refuse public DNS servers such as 8.8.8.8: use the DNS server of your network, or one of your own. Check the terms of the lists, since some are only free for small volumes.

## Limits

- Only IPv4 is checked.
- With an outbound relay, other servers see the address of the relay. SPF is then only checked for a record, and the blacklists only concern the address of this server.
