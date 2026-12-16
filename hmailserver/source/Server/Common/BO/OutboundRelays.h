// Copyright (c) 2026 Bastivan Consulting SAS. Based on hMailServer,
// Copyright (c) 2010 Martin Knafve / hMailServer.com.

#pragma once

#include "Collection.h"

#include "../Persistence/PersistentOutboundRelay.h"
#include "OutboundRelay.h"

namespace HM
{
   class OutboundRelays : public Collection<OutboundRelay, PersistentOutboundRelay>
   {
   public:
      OutboundRelays();
      virtual ~OutboundRelays();

      bool Refresh();

      // The active relays, in the order they should be tried.
      std::vector<std::shared_ptr<OutboundRelay> > GetDeliveryOrder() const;

   protected:
      virtual String GetCollectionName() const { return "OutboundRelays"; }
   };
}
