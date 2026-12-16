<?php
if (!defined('IN_WEBADMIN'))
   exit();

if (hmailGetAdminLevel() != ADMIN_SERVER)
	hmailHackingAttemp(); // Users are not allowed to show this page.

?>
<h1><?php EchoTranslation("Outbound relays")?></h1>
<table border="0" width="100%" cellpadding="5">
<?php

$bgcolor = "#EEEEEE";

$obSettings			= $obBaseApp->Settings();
$obOutboundRelays	= $obSettings->OutboundRelays();

$Count = $obOutboundRelays->Count();

$str_delete = $obLanguage->String("Remove");

for ($i = 0; $i < $Count; $i++)
{
	$obOutboundRelay     = $obOutboundRelays->Item($i);
	$relayname   = $obOutboundRelay->Name;
	$relayid     = $obOutboundRelay->ID;
	
   $relayname = PreprocessOutput($relayname);
   
	echo "<tr bgcolor=\"$bgcolor\">";
	echo "<td width=\"80%\"><a href=\"?page=outboundrelay&action=edit&relayid=$relayid&\">$relayname</a></td>";
	echo "<td width=\"20%\"><a href=\"javascript:PostLink('?page=background_outboundrelay_save&action=delete&relayid=$relayid')\">$str_delete</a></td>";
	echo "</tr>";
	
	if ($bgcolor == "#EEEEEE")
	   $bgcolor = "#DDDDDD";
	else
	   $bgcolor = "#EEEEEE";
}

?>
<tr>
   <td>
      <br>
      <a href="?page=outboundrelay&action=add"><i><?php EchoTranslation("Add")?></i></a>
   </td>
</tr>

</table>