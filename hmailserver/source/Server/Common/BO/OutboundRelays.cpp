// Copyright (c) 2026 Bastivan Consulting SAS. Based on hMailServer,
// Copyright (c) 2010 Martin Knafve / hMailServer.com.

#include "stdafx.h"

#include "OutboundRelays.h"

#include <algorithm>
#include <random>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   OutboundRelays::OutboundRelays()
   {

   }

   OutboundRelays::~OutboundRelays()
   {

   }

   bool
   OutboundRelays::Refresh()
   {
      return DBLoad_(_T("select * from hm_outbound_relays order by relaypriority asc, relayname asc"));
   }

   std::vector<std::shared_ptr<OutboundRelay> >
   OutboundRelays::GetDeliveryOrder() const
   {
      std::vector<std::shared_ptr<OutboundRelay> > result;

      for (std::shared_ptr<OutboundRelay> relay : GetSnapshot())
      {
         if (relay->GetActive() && !relay->GetHostName().IsEmpty())
            result.push_back(relay);
      }

      // Shuffle first. The sort is stable, so relays with the same priority stay shuffled.
      static thread_local std::mt19937 generator{ std::random_device{}() };
      std::shuffle(result.begin(), result.end(), generator);

      std::stable_sort(result.begin(), result.end(),
         [](const std::shared_ptr<OutboundRelay> &first, const std::shared_ptr<OutboundRelay> &second)
         {
            return first->GetPriority() < second->GetPriority();
         });

      return result;
   }
}
