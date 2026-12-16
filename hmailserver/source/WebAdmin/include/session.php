<?php
if (!defined('IN_WEBADMIN'))
   exit();

// Starts the session with a cookie which scripts can't read and which isn't sent with
// cross-site posts. Requires config.php to be loaded.
function StartWebAdminSession()
{
   global $hmail_config;

   ini_set('session.use_strict_mode', '1');
   ini_set('session.use_only_cookies', '1');
   ini_set('session.cookie_httponly', '1');

   // Has no effect before PHP 7.3.
   ini_set('session.cookie_samesite', 'Lax');

   // Login redirects to rooturl, so the cookie can only be limited to https if rooturl is https.
   if (stripos($hmail_config['rooturl'], 'https://') === 0)
      ini_set('session.cookie_secure', '1');

   session_start();
}
?>
