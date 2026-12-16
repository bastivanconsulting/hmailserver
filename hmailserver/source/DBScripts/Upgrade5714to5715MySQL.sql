insert into hm_settings (settingname, settingstring, settinginteger) values ('backupautomatic', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupautomatictime', '', 120);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backuplastrun', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremotetype', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremotehost', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremoteport', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremotepath', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremotesecurity', '', 1);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremoteuser', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremotepassword', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremotekeyfile', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremotehostkey', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremotebucket', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremoteregion', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremotekeep', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupremotestatus', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('backupencryptionpassword', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('ServerCheckHours', '', 6);

insert into hm_settings (settingname, settingstring, settinginteger) values ('ServerCheckIPAddress', '', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('ServerCheckIPService', 'https://checkip.amazonaws.com', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('ServerCheckBlacklists', 'zen.spamhaus.org,bl.spamcop.net,psbl.surriel.com,bl.mailspike.net', 0);

insert into hm_settings (settingname, settingstring, settinginteger) values ('ClusterKey', '', 0);

create table hm_cluster_nodes
(
   nodename varchar(100) not null primary key,
   nodeaddress varchar(255) not null,
   nodeport int not null,
   nodeversion varchar(50) not null,
   nodesynced tinyint not null,
   nodemissing int not null,
   nodelastseen datetime not null
) DEFAULT CHARSET=utf8;

create table hm_cluster_lease
(
   leaseid int not null primary key,
   leaseholder varchar(100) not null,
   leasetoken varchar(50) not null,
   leaserenewed datetime not null
) DEFAULT CHARSET=utf8;

insert into hm_cluster_lease (leaseid, leaseholder, leasetoken, leaserenewed) values (1, '', '', '2001-01-01');

update hm_dbversion set value = 5715;