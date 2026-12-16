<p align="center">
  <img src="hmailserver/installation/logo.svg" alt="hMail V2 logo" width="140">
</p>

<h1 align="center">hMail V2</h1>

<p align="center">
  <strong>The open source email server for Windows.</strong><br>
  Mail, calendar and contacts on your own server: SMTP, IMAP, POP3, webmail and ActiveSync.
</p>

<p align="center">
  <a href="hmailserver/installation/License.rtf"><img src="https://img.shields.io/badge/license-AGPLv3-blue" alt="License: AGPLv3"></a>
  <img src="https://img.shields.io/badge/Windows%20Server-2016%20to%202025-0549f5" alt="Windows Server 2016 to 2025">
  <img src="https://img.shields.io/badge/TLS-1.2%20%7C%201.3-00b8c4" alt="TLS 1.2 and 1.3">
  <img src="https://img.shields.io/badge/status-under%20test-c46e00" alt="Status: under test">
</p>

<p align="center">
  <a href="#features">Features</a> ·
  <a href="#screenshots">Screenshots</a> ·
  <a href="#getting-started">Getting started</a> ·
  <a href="#upgrading-from-hmailserver">Upgrading</a> ·
  <a href="#documentation">Documentation</a> ·
  <a href="BUILDING.md">Building</a>
</p>

<p align="center">
  <img src=".github/images/administrator-home.png" alt="The home page of hMail V2 Administrator, in French" width="85%">
</p>

<p align="center">
  Developed by <a href="https://www.bastivan.consulting">Bastivan Consulting SAS</a>, based on <a href="https://www.hmailserver.com">hMailServer</a>.
</p>

> [!WARNING]
> hMail V2 is under test. Do not use it in production, and back up your data before you upgrade an existing hMailServer. See [what has been tested](#status).

## Features

### Web interface

| | |
|---|---|
| **Webmail** | Read, write and search mail in the browser, on computers and phones, in English and French. Pictures which report back to the sender are blocked. |
| **Calendar** | Day, week and month, with events which repeat. Invitations work with other calendar programs. |
| **Contacts** | Suggested while you write a message. |
| **ActiveSync** | Mail, calendar and contacts on phones and tablets. Off by default: [read about the patents](hmailserver/documentation/book_configuration/reference_activesync.md) first. |
| **Administration** | Domains, accounts, aliases, distribution lists, the delivery queue and the status of the server. |

The web interface is optional, and requires Windows Server. It replaces the former PHP WebAdmin.

### Availability

| | |
|---|---|
| **Cluster** | Two or more servers with the same database. One is active, the others copy the messages and take over within about a minute. Turned off by default: a single server works as before. |
| **Automatic backups** | A backup every day, with an encrypted copy (AES-256) on an FTP, SFTP or S3 server. The copies can also be opened with 7-Zip. |
| **Reliability** | Memory and handle leaks fixed in the server. |

### Delivery

| | |
|---|---|
| **IP and DNS check** | Checks the public IP address, the blacklists, and the MX, SPF and DKIM records of your domains every six hours. |
| **DKIM** | The server generates the key and shows the DNS record to publish. RSA and Ed25519 are supported. SHA-1 is not. |
| **Outbound relays** | Any number of relays, with or without authentication. They are tried in order of priority, and the next one is used when one is not available. |
| **Service addresses** | `postmaster`, `abuse`, `hostmaster`, `security` and `webmaster` are created for new domains, and delivered to one mailbox which can be read in Administrator and forwarded. |

### Security

| | |
|---|---|
| **TLS** | TLS 1.2, TLS 1.3 or both. SSLv3, TLS 1.0 and TLS 1.1 can not be enabled. |
| **Certificates** | Certificates from [Let's Encrypt](https://letsencrypt.org) in one click, renewed automatically without dropping connections. Self-signed certificates for tests and internal networks. |
| **Rate limiting** | Limits of your choice for SMTP connections, messages and recipients, per IP address and per account. |
| **Security check** | A page which compares the settings with what is recommended, and opens the page where each of them is changed. |
| **Protected secrets** | Saved administrator passwords are protected by Windows, and private keys can only be read by administrators and the service. |

### Administration

| | |
|---|---|
| **Administrator** | New look with five main tabs, and a home page which leads to the most common tasks. Available in English, French and Swedish. |
| **Databases** | PostgreSQL, MySQL, MariaDB and Microsoft SQL Server. SQL Server Compact is included for small installations and tests, but Microsoft no longer maintains it. |

## Screenshots

The data in the pictures is made up.

| Webmail | Calendar |
|:---:|:---:|
| <img src=".github/images/web-mail.png" alt="The webmail, in French"> | <img src=".github/images/web-calendar.png" alt="The calendar, in French"> |
| **IP and DNS check** | **Automatic backup** |
| <img src=".github/images/administrator-ip-dns-check.png" alt="The IP and DNS check, in French"> | <img src=".github/images/administrator-automatic-backup.png" alt="The settings of the automatic backup, in French"> |
| **Cluster** | **Service addresses** |
| <img src=".github/images/administrator-cluster.png" alt="The servers of a cluster, in French"> | <img src=".github/images/administrator-service-addresses.png" alt="The service addresses of a domain, in French"> |

## Getting started

### Requirements

- Windows Server 2016, 2019, 2022 or 2025, or Windows 10 version 1607 or later, 64-bit
- .NET Framework 4.8, which is included in Windows Server 2022 and 2025
- For the web interface: Windows Server and the [ASP.NET Core Runtime 10](https://dotnet.microsoft.com/download/dotnet/10.0)

### Web interface

Choose *Mail server with web interface* in the setup program, and open `https://` followed by the name of the server. Replace the self-signed certificate before others use it. [Read more](hmailserver/documentation/book_configuration/reference_webinterface.md)

### Certificates from Let's Encrypt

Open *Security*, *SSL certificates*, add a certificate and choose *Let's Encrypt*. The host names have to point to the server, and port 80 has to be open from Internet, both for the first request and for the renewals. The port can be shared with IIS. Another program which uses it has to be stopped while the certificate is requested.

### Service addresses

They are created when a domain is added in Administrator. For a domain which already exists, open its *Service addresses* tab and choose *Create the addresses*. Addresses which are already in use are not changed. The web interface does not create them.

### Automatic backups

Open *Server*, *Backup*, *Automatic*. Keep the encryption password outside of the server: the copies can not be opened without it. [Read more](hmailserver/documentation/book_configuration/reference_backup.md)

### Cluster

Open *Server*, *Cluster*. All servers have to reach the same PostgreSQL, MySQL, MariaDB or Microsoft SQL Server database, and mail clients need a load balancer or a virtual address to find the active server.

```mermaid
flowchart LR
    C[Mail clients and<br>other mail servers] --> L[Load balancer<br>or MX records]
    L --> A[Active server]
    L -. after a failure .-> P[Passive server]
    A <-->|files, TLS 1.3| P
    A --> D[(Shared database)]
    P --> D
```

[Read more](hmailserver/documentation/book_configuration/reference_cluster.md) before you set it up.

## Upgrading from hMailServer

The Windows service, the COM API, the folders and the program files are still named hMailServer. This is on purpose: the installer upgrades an existing installation, and existing scripts keep working. Try it on a copy of your server first, since **the database is upgraded and can not be downgraded**.

Some things to know before upgrading:

- WebAdmin, which was written in PHP, is no longer included. Delete the copy on your web server and the folder *PHPWebAdmin*, since they get no more updates. The web interface replaces it for the most common tasks.
- A server which supports nothing newer than TLS 1.1 gets its mail without encryption when *STARTTLS (Optional)* is used, and no mail at all when *STARTTLS (Required)* is used.
- The rate limits are on by default, with 500 messages per hour and account. Raise the limit if an account sends newsletters.
- The IP and DNS check is on by default, and contacts `checkip.amazonaws.com` and some blacklists. Enter 0 hours to turn it off.

## Status

| Part | State |
|---|---|
| Server on PostgreSQL | Sending, receiving, backups and the cluster have been tested on one computer. |
| Webmail, calendar, contacts | Tested with a server on the same computer, and in one browser. |
| ActiveSync | Only tested with a simulated phone, not with real devices. |
| Installation of the web interface on Windows Server, and its administration pages | Not tested. |
| MySQL, MariaDB, SQL Server and SQL Server Compact | The upgrade to the database version of this release has not been tested. |
| Cluster on separate computers | Not tested. |
| Copies to FTP with TLS, and to a commercial S3 provider | Not tested. SFTP, FTP without TLS and a local S3 server have been. |
| Let's Encrypt | Only tested against a simulated authority. |
| Regression tests | Have not passed yet. They are not run by GitHub Actions, so a successful build does not mean that the installer has been tested. |

## Documentation

| Topic | |
|---|---|
| Cluster | [reference_cluster.md](hmailserver/documentation/book_configuration/reference_cluster.md) |
| Backup | [reference_backup.md](hmailserver/documentation/book_configuration/reference_backup.md) |
| IP and DNS check | [reference_servercheck.md](hmailserver/documentation/book_configuration/reference_servercheck.md) |
| SMTP, outbound relays and rate limiting | [reference_protocolsmtp.md](hmailserver/documentation/book_configuration/reference_protocolsmtp.md) |
| SSL/TLS | [reference_ssltls.md](hmailserver/documentation/book_configuration/reference_ssltls.md) |
| System requirements | [system_requirements.md](hmailserver/documentation/book_installation/system_requirements.md) |
| Building, testing and releasing | [BUILDING.md](BUILDING.md) |

## Contributing and security

Bug reports and pull requests are welcome in the [issues](https://github.com/bastivanconsulting/hmailserver/issues) of this repository. Do not report a security problem in a public issue. Write to contact@bastivan.com instead.

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org). hMail V2 has not been accepted yet, so the installers are not signed for now. See the [code signing policy](CODE_SIGNING_POLICY.md), which also contains the privacy policy.

## License and credits

hMail V2 is licensed under the [GNU Affero General Public License, version 3](hmailserver/installation/License.rtf), as is hMailServer. If you let others use a modified version over a network, you have to offer them its source code.

- Original software: copyright (c) Martin Knafve / hMailServer.com
- Modifications since December 2026: copyright (c) 2026 Bastivan Consulting SAS

hMail V2 is not affiliated with or endorsed by the hMailServer project.
