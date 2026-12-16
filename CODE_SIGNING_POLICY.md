# Code signing policy

> **Status:** hMail V2 has not been accepted by SignPath Foundation yet. Until then, the installers are not signed. This page describes how they will be signed.

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

## What is signed

- The installer, and the programs of hMail V2 in it. They have the product name `hMail V2` and the same product version, which contains the build number.
- They are built from the source code in this repository by [GitHub Actions](.github/workflows/build.yml). Nothing which has been built on a private computer is signed.
- Components of others, such as OpenSSL, 7-Zip and the runtimes of Microsoft, are not signed with this certificate. They are included as they were published, or built from their source code by the same workflow.

hMail V2 is a fork of [hMailServer](https://github.com/hmailserver/hmailserver) by Martin Knafve. The changes are described in the [README](README.md).

## Roles

| Role | Members |
|---|---|
| Authors, who may change the source code | [Members of Bastivan Consulting](https://github.com/orgs/bastivanconsulting/people) |
| Reviewers, who review changes proposed by others | [Members of Bastivan Consulting](https://github.com/orgs/bastivanconsulting/people) |
| Approvers, who approve each signing request | [Owners of Bastivan Consulting](https://github.com/orgs/bastivanconsulting/people?query=role%3Aowner) |

All of them have to use multi-factor authentication for GitHub and SignPath. Every release is approved by hand before it is signed.

## Privacy policy

hMail V2 does not send usage data, crash reports or any other information to Bastivan Consulting or SignPath.

An email server has to communicate with other systems. This is what hMail V2 connects to:

| Connection | When |
|---|---|
| Mail servers, relays and external accounts | To deliver and download messages, as set up by the administrator. |
| DNS servers | To find the mail servers of recipients, and to check senders with SPF, DKIM and DMARC. The IP and DNS check looks up the records of the own domains. The DKIM page also looks up the published key when *Check DNS* is chosen. |
| `checkip.amazonaws.com` | Every six hours, to find the public IP address of the server for the IP and DNS check. Only this address is seen. It's not contacted if the address is entered, or if the check is turned off. Another service can be set. |
| DNS blacklists, for the IP and DNS check | Every six hours, to see whether the public IP address of the server is blacklisted. The lists can be changed, and the check can be turned off. |
| FTP, SFTP or S3 server | To copy the backups, if the administrator has set up such a server. They are encrypted before they are sent. |
| Other servers of the cluster | To copy messages, certificates and DKIM keys, if the administrator has set up a cluster. The connections are encrypted. |
| DNS blacklists and SURBL servers | To check the IP addresses of senders and the links in messages, if such lists are turned on. The operator of the list sees what is looked up. |
| SpamAssassin and ClamAV | To scan messages, if they are turned on and at the address which the administrator enters. |
| [Let's Encrypt](https://letsencrypt.org/privacy/) | Only after the administrator has requested a certificate and accepted the terms, and then to renew it. The host names and the IP address of the server are sent, and the host names become public. |
| `mail.hmailserver.com` | Only when the administrator runs the diagnostics, to test the outgoing port 25. Another server can be entered. |

The web interface only connects to the mail server. When a user asks for the pictures of a message, the web browser of the user gets them from the servers which the sender has chosen.

The Help buttons open the documentation in the web browser.

Messages, accounts and logs are stored on the server where hMail V2 is installed. The organization which runs the server is responsible for them.

## Installation and removal

The installer tells what it installs before it changes anything. hMail V2 is removed under *Installed apps* in Windows. The database and the messages are kept unless the administrator deletes them.

## Reporting a problem

Write to contact@bastivan.com if a signed file seems to be harmful, or to have been signed by mistake. Misuse of the certificate can also be reported to support@signpath.io.
