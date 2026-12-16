// Copyright (c) 2026 Bastivan Consulting SAS. Based on hMailServer,
// Copyright (c) 2010 Martin Knafve / hMailServer.com.

#pragma once

#include "../TCPIP/SocketConstants.h"

namespace HM
{
   // A remote SMTP server which outgoing mail is handed to, instead of to the servers of
   // the recipients' domains.
   class OutboundRelay : public BusinessObject<OutboundRelay>
   {
   public:
      OutboundRelay();
      virtual ~OutboundRelay();

      String GetName() const { return name_; }
      void SetName(const String &value) { name_ = value; }

      bool GetActive() const { return active_; }
      void SetActive(bool value) { active_ = value; }

      // Relays with a lower number are tried first. Those which share a number are tried in
      // random order, which spreads the load between them.
      int GetPriority() const { return priority_; }
      void SetPriority(int value) { priority_ = value; }

      String GetHostName() const { return host_name_; }
      void SetHostName(const String &value) { host_name_ = value; }

      int GetPort() const { return port_; }
      void SetPort(int value) { port_ = value; }

      ConnectionSecurity GetConnectionSecurity() const { return connection_security_; }
      void SetConnectionSecurity(ConnectionSecurity value) { connection_security_ = value; }

      bool GetRequiresAuthentication() const { return requires_authentication_; }
      void SetRequiresAuthentication(bool value) { requires_authentication_ = value; }

      String GetUsername() const { return username_; }
      void SetUsername(const String &value) { username_ = value; }

      String GetPassword() const { return password_; }
      void SetPassword(const String &value) { password_ = value; }

      bool XMLStore(XNode *parent_node, int options);
      bool XMLLoad(XNode *node, int options);
      bool XMLLoadSubItems(XNode *node, int options) { return true; }

   private:

      String name_;
      bool active_;
      int priority_;
      String host_name_;
      int port_;
      ConnectionSecurity connection_security_;
      bool requires_authentication_;
      String username_;
      String password_;
   };
}
