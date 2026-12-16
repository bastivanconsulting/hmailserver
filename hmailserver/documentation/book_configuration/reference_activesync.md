---
title: "ActiveSync"
slug: reference_activesync
parent: book_configuration
index: 0
is_book: false
---

## Overview

With Exchange ActiveSync, phones and tablets synchronize mail, calendar and contacts with hMail V2, and new messages arrive right away. It's a part of the [web interface](?page=reference_webinterface), and is turned off by default.

## Before you turn it on

> Exchange ActiveSync is a technology of Microsoft, which [licenses the patents](https://www.microsoft.com/en-us/legal/intellectualproperty/tech-licensing/programs) for it. hMail V2 does not include such a license. Find out whether you need one before you use ActiveSync, in particular for customers. IMAP works with all phones and needs none, but does not synchronize the calendar and contacts of hMail V2.

## Set up

1. Set a [certificate](?page=reference_webinterface) which the devices trust. Self-signed certificates are normally refused.
2. Set `EnableActiveSync` to `true` in the section `hMail` of *C:\ProgramData\hMailServer\Web\appsettings.json*.
3. Restart the hMailWeb service.

Add an account of the type *Exchange* or *Microsoft Exchange ActiveSync* on the device:

| Field | Value |
|---|---|
| Email address and user name | The full address, such as `user@example.com` |
| Server | The name in the certificate, such as `mail.example.com` |
| Domain | Empty |
| Use SSL | Yes |

The server has to be entered by hand, since Autodiscover is not supported. Many devices only allow ActiveSync on port 443.

## What works

- Mail in all folders: reading, sending, answering, forwarding, moving, deleting, flags, attachments and search.
- The calendar, with events which repeat, and answers to invitations.
- Contacts.

Tasks, notes, shared calendars, the global address list and remote wipe are not supported. Versions 14.0 and 14.1 of the protocol are supported.

The state of the devices is kept in *C:\ProgramData\hMailServer\Web\Devices*. In a [cluster](?page=reference_cluster) it's not copied to the other servers, so the devices synchronize from the beginning after a failover. Nothing is lost.

## Problems

- *The account can not be verified*: check the certificate and the port by opening `https://mail.example.com/` in the browser of the device.
- Nothing after a few failed attempts: the address or the user is blocked for 15 minutes. A device with an old password causes this, so change the password on the device too.
- Connections which stay open for a long time are normal, because the device waits for new messages. A firewall or reverse proxy should allow them for at least 30 minutes.
