// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#include "stdafx.h"
#include "PersistentOutboundRelay.h"

#include "../BO/OutboundRelay.h"
#include "../Util/Crypt.h"

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   PersistentOutboundRelay::PersistentOutboundRelay()
   {

   }

   PersistentOutboundRelay::~PersistentOutboundRelay()
   {

   }

   bool
   PersistentOutboundRelay::DeleteObject(std::shared_ptr<OutboundRelay> pSR)
   {
      assert(pSR->GetID());

      bool bResult = false;
      if (pSR->GetID() > 0)
      {
         SQLCommand command("delete from hm_outbound_relays where relayid = @RELAYID");
         command.AddParameter("@RELAYID", pSR->GetID());

         bResult = Application::Instance()->GetDBManager()->Execute(command);
      }

      return bResult;

   }

   bool
   PersistentOutboundRelay::SaveObject(std::shared_ptr<OutboundRelay> pSR, String &errorMessage, PersistenceMode mode)
   {
      if (pSR->GetName().IsEmpty() || pSR->GetHostName().IsEmpty())
      {
         errorMessage = "A relay must have a name and a host name.";
         return false;
      }

      if (pSR->GetPort() < 1 || pSR->GetPort() > 65535)
      {
         errorMessage = "The port must be between 1 and 65535.";
         return false;
      }

      if (pSR->GetRequiresAuthentication() && pSR->GetUsername().IsEmpty())
      {
         errorMessage = "A user name is required when the relay requires authentication.";
         return false;
      }

      return SaveObject(pSR);
   }

   bool
   PersistentOutboundRelay::SaveObject(std::shared_ptr<OutboundRelay> pSR)
   {
      SQLStatement oStatement;
      oStatement.SetTable("hm_outbound_relays");

      oStatement.AddColumn("relayname", pSR->GetName());

      oStatement.AddColumn("relayactive", pSR->GetActive() ? 1 : 0);
      oStatement.AddColumn("relaypriority", pSR->GetPriority());
      oStatement.AddColumn("relayhostname", pSR->GetHostName());
      oStatement.AddColumn("relayport", pSR->GetPort());
      oStatement.AddColumn("relayconnectionsecurity", pSR->GetConnectionSecurity());
      oStatement.AddColumn("relayuseauthentication", pSR->GetRequiresAuthentication() ? 1 : 0);
      oStatement.AddColumn("relayusername", pSR->GetUsername());
      oStatement.AddColumn("relaypassword", Crypt::Instance()->EnCrypt(pSR->GetPassword(), Crypt::ETBlowFish));

      if (pSR->GetID() == 0)
      {
         oStatement.SetStatementType(SQLStatement::STInsert);
         oStatement.SetIdentityColumn("relayid");
      }
      else
      {
         oStatement.SetStatementType(SQLStatement::STUpdate);

         String sWhere;
         sWhere.Format(_T("relayid = %d"), (unsigned int) pSR->GetID());
         oStatement.SetWhereClause(sWhere);
      }

      bool bNewObject = pSR->GetID() == 0;

      // Save and fetch ID
      __int64 iDBID = 0;
      bool bRetVal = Application::Instance()->GetDBManager()->Execute(oStatement, bNewObject ? &iDBID : 0);
      if (bRetVal && bNewObject)
         pSR->SetID((int) iDBID);
      return bRetVal;
   }

   bool
   PersistentOutboundRelay::ReadObject(std::shared_ptr<OutboundRelay> pSR, int lDBID)
   {
      SQLCommand command("select * from hm_outbound_relays where relayid = @RELAYID");
      command.AddParameter("@RELAYID", lDBID);

      bool bResult = ReadObject(pSR, command);

      return bResult;
   }


   bool
   PersistentOutboundRelay::ReadObject(std::shared_ptr<OutboundRelay> pSR, const SQLCommand &command)
   {
      std::shared_ptr<DALRecordset> pRS = Application::Instance()->GetDBManager()->OpenRecordset(command);
      if (!pRS)
         return false;

      bool bRetVal = false;
      if (!pRS->IsEOF())
      {
         bRetVal = ReadObject(pSR, pRS);
      }
  
      return bRetVal;
   }



   bool
   PersistentOutboundRelay::ReadObject(std::shared_ptr<OutboundRelay> pSR, std::shared_ptr<DALRecordset> pRS)
   {
      pSR->SetID(pRS->GetLongValue("relayid"));
      
      pSR->SetActive(pRS->GetLongValue("relayactive") == 1);
      pSR->SetPriority(pRS->GetLongValue("relaypriority"));
      pSR->SetHostName(pRS->GetStringValue("relayhostname"));
      pSR->SetPort(pRS->GetLongValue("relayport"));
      pSR->SetConnectionSecurity((ConnectionSecurity) pRS->GetLongValue("relayconnectionsecurity"));
      pSR->SetRequiresAuthentication(pRS->GetLongValue("relayuseauthentication") == 1);
      pSR->SetUsername(pRS->GetStringValue("relayusername"));
      pSR->SetPassword(Crypt::Instance()->DeCrypt(pRS->GetStringValue("relaypassword"), Crypt::ETBlowFish));

      pSR->SetName(pRS->GetStringValue("relayname"));
  
      return true;
   }
}