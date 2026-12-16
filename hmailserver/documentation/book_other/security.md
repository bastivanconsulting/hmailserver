---
title: "Security"
slug: security
parent: book_other
index: 0
is_book: false
---

## The service account

The hMailServer service runs as the virtual account `NT SERVICE\hMailServer`. The
account belongs to the service alone and has no password. If Windows cannot apply the
account, the service runs as `LocalSystem` instead.

## Where hMailServer stores its data

Everything the server writes is kept under `C:\ProgramData\hMailServer`:

| Item | Contains |
| --- | --- |
| `hMailServer.ini` | The database password and the hMailServer administrator password |
| `Data` | All messages |
| `Database` | The built-in database, if one is used |
| `Logs` | The log files |
| `Events` | The event handler scripts |
| `Temp` | Temporary files |

## Default permissions

The installer removes the inherited permissions on the folder and grants these:

| Account | Access |
| --- | --- |
| `NT SERVICE\hMailServer` | Full control |
| `SYSTEM` | Full control |
| `Administrators` | Full control |
| `Users` | Read and execute, for the `Logs` folder only |

Users are given read access to the logs so that whoever administers the server can open
them without elevating. The logs contain the addresses of senders and recipients.

The private keys in `Data\Certificates` and `Data\DKIM` are always restricted to the
service, `SYSTEM` and the administrators, and so are the backups. A backup contains the
messages, the passwords and the private keys, so keep it as safe as the server itself.

## Restricting access

Installations made before hMail V2 version 5.8.0 build 2877 let all users read the whole
folder. Setup does not change the permissions of an existing folder, since they may have
been set on purpose.

Read access to the folder is also read access to the messages and to
`hMailServer.ini`. The database password in `hMailServer.ini` is obfuscated rather
than encrypted, so anyone who can read the file can recover it.

If other people log on to the computer that runs hMailServer, remove the read access.
Run this in an elevated command prompt:

```
icacls "C:\ProgramData\hMailServer" /remove:g *S-1-5-32-545
icacls "C:\ProgramData\hMailServer\Logs" /grant *S-1-5-32-545:(OI)(CI)RX
```

`S-1-5-32-545` is the Users group. The SID is used instead of the name because the
name is translated on non-English versions of Windows.

The second line lets the users open the logs. Leave it out if they should not.

Afterwards the other folders can only be opened by a program that runs elevated. The
button in hMailServer Administrator that opens the event handler folder stops working:
Windows Explorer opens the Documents folder instead of the folder it was asked for.

## Unattended installation

A new installation with `/SILENT` or `/VERYSILENT` requires `/ADMINPASSWORD=<password>`,
with at least 5 characters. Without it nothing is installed.
