// Copyright (c) 2026 Bastivan Consulting SAS. Based on hMailServer,
// Copyright (c) 2010 Martin Knafve / hMailServer.com.

#include "stdafx.h"

#include "OutboundRelay.h"

#include "../Util/Crypt.h"

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   OutboundRelay::OutboundRelay() :
      active_(true),
      priority_(10),
      port_(587),
      connection_security_(CSSTARTTLSRequired),
      requires_authentication_(false)
   {

   }

   OutboundRelay::~OutboundRelay()
   {

   }

   bool
   OutboundRelay::XMLStore(XNode *parent_node, int options)
   {
      XNode *node = parent_node->AppendChild(_T("OutboundRelay"));

      node->AppendAttr(_T("Name"), name_);
      node->AppendAttr(_T("Active"), active_ ? _T("1") : _T("0"));
      node->AppendAttr(_T("Priority"), StringParser::IntToString(priority_));
      node->AppendAttr(_T("HostName"), host_name_);
      node->AppendAttr(_T("Port"), StringParser::IntToString(port_));
      node->AppendAttr(_T("ConnectionSecurity"), StringParser::IntToString(connection_security_));
      node->AppendAttr(_T("RequiresAuthentication"), requires_authentication_ ? _T("1") : _T("0"));
      node->AppendAttr(_T("Username"), username_);
      node->AppendAttr(_T("Password"), Crypt::Instance()->EnCrypt(password_, Crypt::ETBlowFish));

      return true;
   }

   bool
   OutboundRelay::XMLLoad(XNode *node, int options)
   {
      name_ = node->GetAttrValue(_T("Name"));
      active_ = node->GetAttrValue(_T("Active")) == _T("1");
      priority_ = _ttoi(node->GetAttrValue(_T("Priority")));
      host_name_ = node->GetAttrValue(_T("HostName"));
      port_ = _ttoi(node->GetAttrValue(_T("Port")));
      connection_security_ = (ConnectionSecurity) _ttoi(node->GetAttrValue(_T("ConnectionSecurity")));
      requires_authentication_ = node->GetAttrValue(_T("RequiresAuthentication")) == _T("1");
      username_ = node->GetAttrValue(_T("Username"));
      password_ = Crypt::Instance()->DeCrypt(node->GetAttrValue(_T("Password")), Crypt::ETBlowFish);

      return true;
   }
}
