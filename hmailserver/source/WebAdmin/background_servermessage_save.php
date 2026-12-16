<?php
   if (!defined('IN_WEBADMIN'))
      exit();

   if (hmailGetAdminLevel() != ADMIN_SERVER)
   	hmailHackingAttemp(); // The user is not server administrator.
   
   $messageid	      = hmailGetVar("messageid",0);
   $messagetext	   = hmailGetVar("messagetext",0);
   
   $obServerMessage     = $obBaseApp->Settings->ServerMessages->ItemByDBID($messageid);
   
   $obServerMessage->Text = $messagetext;
   $obServerMessage->Save();
   
   header("Location: index.php?page=servermessage&messageid=$messageid");
?>

