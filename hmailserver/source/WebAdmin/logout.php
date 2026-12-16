<?php
define('IN_WEBADMIN', true);
require_once("config.php");
require_once("include/session.php");

StartWebAdminSession();
session_destroy();

?>

<html>
	<head>
		<title></title>
		<meta http-equiv='refresh' content='0;URL=<?php echo $hmail_config['rooturl'] . "index.php"?>'>
	</head>
	<body>
	
	</body>
</html>