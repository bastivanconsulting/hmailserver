<?php
   if (!defined('IN_WEBADMIN'))
      exit();

   if (hmailGetAdminLevel() != ADMIN_SERVER)
      hmailHackingAttemp(); // The user is not server administrator.

   $action  = hmailGetVar("action","");
   $relayid = hmailGetVar("relayid",0,true);

   $obOutboundRelays = $obBaseApp->Settings->OutboundRelays;

   if ($action == "edit")
      $obRelay = $obOutboundRelays->ItemByDBID($relayid);
   elseif ($action == "add")
      $obRelay = $obOutboundRelays->Add();
   elseif ($action == "delete")
   {
      $obOutboundRelays->DeleteByDBID($relayid);
      header("Location: index.php?page=outboundrelays");
      exit();
   }
   else
      hmailHackingAttemp();

   $obRelay->Name = hmailGetVar("relayname","");
   $obRelay->Active = hmailGetVar("relayactive","0") == "1";
   $obRelay->Priority = hmailGetVar("relaypriority",10,true);
   $obRelay->HostName = hmailGetVar("relayhostname","");
   $obRelay->Port = hmailGetVar("relayport",587,true);
   $obRelay->ConnectionSecurity = hmailGetVar("relayconnectionsecurity",CONNECTION_SECURITY_STARTTLSREQUIRED,true);
   $obRelay->RequiresAuthentication = hmailGetVar("relayrequiresauth","0") == "1";
   $obRelay->Username = hmailGetVar("relayusername","");

   // Left empty when the password should not be changed.
   $password = hmailGetPostVar("relaypassword","");
   if ($password != "")
      $obRelay->SetPassword($password);

   $obRelay->Save();

   header("Location: index.php?page=outboundrelays");
?>
