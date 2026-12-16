// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#pragma once

namespace HM
{
   class Message;
   class RuleResult;
   class ServerInfo;
   class MessageRecipient;

   class ServerTargetResolver
   {
   public:
      ServerTargetResolver(std::shared_ptr<Message> message, const RuleResult &globalRuleResult);
      ~ServerTargetResolver(void);
      
      std::map<std::shared_ptr<ServerInfo>, std::vector<std::shared_ptr<MessageRecipient> > > Resolve();

      

   private:

      std::map<std::shared_ptr<ServerInfo>, std::vector<std::shared_ptr<MessageRecipient> > > CreateDistinctMap(std::map<std::shared_ptr<ServerInfo>, std::vector<std::shared_ptr<MessageRecipient> > > serverInfos);

      std::shared_ptr<ServerInfo> GetFixedSMTPHostForDomain_(const String &sDomain);
      const std::vector<std::shared_ptr<ServerInfo> > &GetRelays_();
      static std::shared_ptr<ServerInfo> CreateFixedServerInfo_(const String &sSMTPHost, int lPort, const String &sUsername, const String &sPassword, ConnectionSecurity connection_security);

      std::shared_ptr<Message> message_;
      const RuleResult &_globalRuleResult;

      std::vector<std::shared_ptr<ServerInfo> > relays_;
      bool relays_loaded_;
   };
}