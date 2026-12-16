// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#pragma once

namespace HM
{
   class OutboundRelay;
   enum PersistenceMode;

   class PersistentOutboundRelay
   {
   public:
	   PersistentOutboundRelay();
	   virtual ~PersistentOutboundRelay();

      static bool DeleteObject(std::shared_ptr<OutboundRelay> pSR);
      static bool SaveObject(std::shared_ptr<OutboundRelay> pSR);
      static bool SaveObject(std::shared_ptr<OutboundRelay> pSR, String &errorMessage, PersistenceMode mode);

      static bool ReadObject(std::shared_ptr<OutboundRelay> pSR, std::shared_ptr<DALRecordset> pRS);
      static bool ReadObject(std::shared_ptr<OutboundRelay> pSR, const SQLCommand &command);
      static bool ReadObject(std::shared_ptr<OutboundRelay> pSR, int ObjectID);
   };

}
