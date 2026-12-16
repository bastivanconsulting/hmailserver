---
title: "Web interface"
slug: reference_webinterface
parent: book_configuration
index: 0
is_book: false
---

## Overview

The web interface of hMail V2 gives users their mail, calendar and contacts in a web browser, on computers and phones, in English and French. Administrators use the same pages for domains, accounts, aliases, distribution lists, the delivery queue and the status of the server. It replaces PHPWebAdmin.

It's optional, and runs as a service of its own, *hMailWeb*. Neither IIS nor PHP is needed.

## Requirements

- Windows Server 2016 or later. It can not be installed on Windows 10 or 11.
- The [ASP.NET Core Runtime 10](https://dotnet.microsoft.com/download/dotnet/10.0) (x64). It's not part of the setup program.
- hMail V2 on the same server, with IMAP on port 143 and SMTP on port 587.

## Installation

Run the setup program and choose *Mail server with web interface*. Enter the port, normally 443, which is opened in the firewall of Windows. If IIS uses 443, choose another one such as 8443.

Use `/COMPONENTS="server,admintools,web"` and `/WEBPORT=443` for an unattended installation.

To remove only the web interface, run `hMailWeb.exe /uninstall` as an administrator in the *Web* folder.

## Certificate

Setup creates a self-signed certificate, so that connections are encrypted from the start. Web browsers warn about it, and most phones refuse it. Set your own in *C:\ProgramData\hMailServer\Web\appsettings.json*:

```json
{
  "Kestrel": {
    "Endpoints": {
      "Web": {
        "Url": "https://*:443",
        "Certificate": {
          "Path": "C:\\ProgramData\\hMailServer\\Web\\mail.example.com.pem",
          "KeyPath": "C:\\ProgramData\\hMailServer\\Web\\mail.example.com.key"
        }
      }
    }
  }
}
```

A .pfx file needs `Path` and `Password` instead. Keep the files in this folder, since the service can read it and other users can not. Restart the hMailWeb service afterwards.

The certificates which Administrator gets from Let's Encrypt can only be read by administrators and the mail service, so the web interface does not use them by itself. They have to be copied, also after a renewal.

## Where the data is

Events and contacts are messages in the IMAP folders *hMail Calendar* and *hMail Contacts* of each account. They are included in backups, in the quota and in a cluster. Mail clients show these folders as well, and they should not be changed there.

Calendars are not shared between users. Invitations are sent as email, and work with other calendar programs.

## Administration

| Who | What |
|---|---|
| The user *Administrator*, with the main password | Everything in the administration pages. This user has no mailbox. |
| Accounts with *Server administration* | Their mail, and everything in the administration pages. |
| Accounts with *Domain administration* | Their mail, and the accounts, aliases and lists of their domain. |
| Other accounts | Their mail and their own settings. |

Protocols, security, anti-spam, certificates, backups and the cluster are set up in Administrator. To turn off the administration pages, set `EnableAdministration` to `false`. Users can then not change their automatic reply, forwarding, signature and password either, because these use the same COM API.

## Settings

In the section `hMail` of *C:\ProgramData\hMailServer\Web\appsettings.json*. Restart the hMailWeb service after a change.

| Setting | Default | Meaning |
|---|---|---|
| `ImapHost`, `ImapPort` | `127.0.0.1`, `143` | Where messages are read. |
| `SmtpHost`, `SmtpPort` | `127.0.0.1`, `587` | Where messages are sent. |
| `Security` | `Auto` | `Auto` uses STARTTLS if the server offers it. `Ssl` and `None` can be chosen. |
| `EnableActiveSync` | `false` | See [ActiveSync](?page=reference_activesync). |
| `EnableAdministration` | `true` | See above. |
| `SessionMinutes` | `60` | Users are signed out when they have not done anything for this long, also if the page is still open. |
| `MaxMessageMegabytes` | `25` | The largest message which can be sent. |
| `TrustedProxies` | none | The addresses of reverse proxies in front of the web interface, such as `[ "192.168.1.5" ]`. |

## Security

- After 10 failed attempts from an address, or 20 for a user, no one can sign in from there or as this user for 15 minutes. [Auto-ban](?page=reference_autoban) does not block the server itself, so that one user can not lock out the others.
- Behind a reverse proxy, set `TrustedProxies`. Otherwise all users share the address of the proxy, and are blocked together.
- Passwords are only kept in memory, as long as the user is signed in. All users have to sign in again when the service is restarted.
- When a password is changed, or an account is turned off, its sessions and devices are signed out within a few minutes.
- Scripts and forms are removed from messages. Pictures from Internet are only shown when the user asks for it.
- The service runs as `NT SERVICE\hMailWeb`. This account can only read its own folder, and connect to the COM API, which still asks for a password.

## Cluster

Install the web interface on each server. It works on the server which is active, so use the same load balancer or virtual address as for IMAP. Users have to sign in again after a failover.
