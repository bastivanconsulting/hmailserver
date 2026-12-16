---
title: "Cluster"
slug: reference_cluster
parent: book_configuration
index: 0
is_book: false
---

## Overview

A cluster is two or more servers with hMail V2 which use the same database. One of them is active and handles all mail. The others are passive: they copy the messages, and one of them takes over if the active server stops. A cluster makes the service more available. It does not make it faster.

## Requirements

- A PostgreSQL, MySQL, MariaDB or Microsoft SQL Server database which all servers can reach. The built-in database can not be used. The database should not run on one of the mail servers, and needs a redundancy of its own: without it, no mail server can work.
- The same version of hMail V2 on all servers.
- The same path to the data directory on all servers, since the database contains the paths of the certificates and DKIM keys.
- Port 14390 (TCP) open between the servers, but not from Internet.

## Set up

1. Choose *Server*, *Cluster* on the server which has the messages. Turn on the cluster, check the name and the address, and restart the server.
2. Install hMail V2 on the second server, with the same database. Do not create a new one.
3. Turn on the cluster on the second server as well, and restart it. It's shown as *Copying* until it has all messages, and then as *Passive*.

Mail clients and other servers have to find the server which is active. The passive servers do not answer on the mail ports, so use one of these:

- an MX record for each server, for incoming mail. Other servers try the next one by themselves.
- a load balancer or a virtual address which checks whether port 25, 143 or 993 answers, for mail clients.

Change settings in Administrator on the active server only. The active server would not notice changes made on another one.

## How it works

The active server renews a lease in the database every five seconds. If it has not been renewed for a minute, a passive server takes over. A server which loses the contact with the database stops after 40 seconds, so that there are never two active servers. If it can't stop in time, its process ends and Windows starts the service again.

New messages are copied within a few seconds. If the active server fails before a message has been copied, the message is not lost: it's shown as temporarily unavailable, and fetched when the server is back. If the disk of the failed server is lost, so are the messages which had not been copied yet.

Message files, certificates and DKIM keys are sent between the servers with TLS 1.3. The key is created automatically and is stored in the database. Files of deleted messages are removed from the passive servers within about a day. Files of messages which a script changes after the delivery are not copied again.

Event scripts, the ini file and the logs are not copied.

## Let another server take over

This button moves the work to another server within a few seconds, for example before an update of Windows. It requires a passive server which has all messages.
