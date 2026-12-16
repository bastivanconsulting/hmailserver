insert into hm_settings (settingname, settingstring, settinginteger) values ('SMTPRateLimitEnabled', '', 1)

insert into hm_settings (settingname, settingstring, settinginteger) values ('SMTPRateLimitConnections', '', 60)

insert into hm_settings (settingname, settingstring, settinginteger) values ('SMTPRateLimitMessages', '', 60)

insert into hm_settings (settingname, settingstring, settinginteger) values ('SMTPRateLimitAccountMessages', '', 500)

insert into hm_settings (settingname, settingstring, settinginteger) values ('SMTPRateLimitAccountRecipients', '', 2000)

update hm_settings set settinginteger = 24 where settingname = 'SslVersions'

update hm_settings set settingstring = 'ECDHE-ECDSA-AES128-GCM-SHA256:ECDHE-RSA-AES128-GCM-SHA256:ECDHE-ECDSA-AES256-GCM-SHA384:ECDHE-RSA-AES256-GCM-SHA384:ECDHE-ECDSA-CHACHA20-POLY1305:ECDHE-RSA-CHACHA20-POLY1305:DHE-RSA-AES128-GCM-SHA256:DHE-RSA-AES256-GCM-SHA384' where settingname = 'SslCipherList' and settingstring like '%:ECDHE-RSA-RC4-SHA:ECDHE-ECDSA-RC4-SHA:AES128:AES256:RC4-SHA:HIGH:%'

create table hm_outbound_relays
(
   relayid int identity(1,1) not null,
   relayname nvarchar(100) not null,
   relayactive tinyint not null,
   relaypriority int not null,
   relayhostname nvarchar(255) not null,
   relayport int not null,
   relayconnectionsecurity tinyint not null,
   relayuseauthentication tinyint not null,
   relayusername nvarchar(255) not null,
   relaypassword nvarchar(255) not null
)

ALTER TABLE hm_outbound_relays ADD CONSTRAINT hm_outbound_relays_pk PRIMARY KEY NONCLUSTERED (relayid)

update hm_dbversion set value = 5714