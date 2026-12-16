<?php
   
   if (!defined('IN_WEBADMIN'))
      exit();

   $domainid	= hmailGetVar("domainid",0,true);
   $aliasid 	= hmailGetVar("aliasid",0,true);
   $action	   = hmailGetVar("action","");
   
   $obDomain	= $obBaseApp->Domains->ItemByDBID($domainid);
   
   if (hmailGetAdminLevel() == 0)
      hmailHackingAttemp();
   
   if (hmailGetAdminLevel() == 1 && $domainid != hmailGetDomainID())
   	hmailHackingAttemp(); // Domain admin but not for this domain.

   if ($action == "add")
   {
      $result = IsAddAllowed($obDomain);
      
      if ($result != "")
      {
         header("Location: index.php?page=alias&action=$action&domainid=$domainid&aliasid=$aliasid&error_message=" . urlencode($result));  
         exit();        
      } 
      
   }   	
   	
   if ($action == "edit")
      $obAlias = $obDomain->Aliases->ItemByDBID($aliasid);  
   elseif ($action == "add")
      $obAlias = $obDomain->Aliases->Add();  
   elseif ($action == "delete")
   {
      $obDomain->Aliases->DeleteByDBID($aliasid);  
      header("Location: index.php?page=aliases&domainid=$domainid");
      exit();
   }
   
   $domainname = $obDomain->Name;
   	
   $aliasname    = hmailGetVar("aliasname","");
   $aliasvalue   = hmailGetVar("aliasvalue","");
   $aliasactive  = hmailGetVar("aliasactive","0");
   
   $obAlias->Name = $aliasname . "@" . $domainname;
   $obAlias->Value = $aliasvalue;
   $obAlias->Active = $aliasactive;
   
   $obAlias->Save();
   $aliasid = $obAlias->ID;
   
   header("Location: index.php?page=alias&action=edit&domainid=$domainid&aliasid=$aliasid");
   
   function IsAddAllowed($obDomain)
   {
      if (!$obDomain->MaxNumberOfAliasesEnabled)
         return "";
      
      if ($obDomain->Aliases->Count >= $obDomain->MaxNumberOfAliases)
         return "The maximum number of aliases has been created.";
        
      return "";
   }   
?>

