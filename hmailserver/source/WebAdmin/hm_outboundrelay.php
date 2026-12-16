<?php
if (!defined('IN_WEBADMIN'))
   exit();

if (hmailGetAdminLevel() != ADMIN_SERVER)
   hmailHackingAttemp(); // The user is not server administrator

$relayid = hmailGetVar("relayid",0,true);
$action  = hmailGetVar("action","");

$name = "";
$active = 1;
$priority = 10;
$hostname = "";
$port = 587;
$ConnectionSecurity = CONNECTION_SECURITY_STARTTLSREQUIRED;
$requiresauth = 0;
$username = "";

if ($action == "edit")
{
   $obRelay = $obBaseApp->Settings->OutboundRelays->ItemByDBID($relayid);

   $name = $obRelay->Name;
   $active = $obRelay->Active;
   $priority = $obRelay->Priority;
   $hostname = $obRelay->HostName;
   $port = $obRelay->Port;
   $ConnectionSecurity = $obRelay->ConnectionSecurity;
   $requiresauth = $obRelay->RequiresAuthentication;
   $username = $obRelay->Username;
}

$securityOptions = array(
   CONNECTION_SECURITY_NONE => "None",
   CONNECTION_SECURITY_STARTTLSOPTIONAL => "STARTTLS (Optional)",
   CONNECTION_SECURITY_STARTTLSREQUIRED => "STARTTLS (Required)",
   CONNECTION_SECURITY_TLS => "SSL/TLS");
?>

<h1><?php EchoTranslation("Outbound relay")?></h1>

<form action="index.php" method="post" onSubmit="return formCheck(this);">

   <?php
      PrintHiddenCsrfToken();
      PrintHidden("page", "background_outboundrelay_save");
      PrintHidden("action", $action);
      PrintHidden("relayid", $relayid);
   ?>

   <div class="tabber">
      <div class="tabbertab">
         <h2><?php EchoTranslation("General")?></h2>

         <table border="0" width="100%" cellpadding="5">
         <?php
            PrintPropertyEditRow("relayname", "Name", $name, 30);
            PrintCheckboxRow("relayactive", "Enabled", $active);
            PrintPropertyEditRow("relaypriority", "Priority (lower is tried first)", $priority, 5, "number");
            PrintPropertyEditRow("relayhostname", "Host name", $hostname, 40);
            PrintPropertyEditRow("relayport", "TCP/IP port", $port, 5, "number");
         ?>
            <tr>
               <td><?php EchoTranslation("Connection security")?></td>
               <td>
                  <select name="relayconnectionsecurity">
                  <?php
                     foreach ($securityOptions as $value => $caption)
                     {
                        $selected = $ConnectionSecurity == $value ? "selected" : "";
                        echo "<option value=\"$value\" $selected>" . PreprocessOutput($obLanguage->String($caption)) . "</option>";
                     }
                  ?>
                  </select>
               </td>
            </tr>
         <?php
            PrintCheckboxRow("relayrequiresauth", "Server requires authentication", $requiresauth);
            PrintPropertyEditRow("relayusername", "User name", $username, 30);
            PrintPasswordEntry("relaypassword", "Password", 30);
         ?>
         </table>
      </div>
   </div>
   <?php
      PrintSaveButton();
   ?>
</form>
