// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#include "stdafx.h"
#include "COMError.h"
#include "InterfaceOutboundRelays.h"

#include "../Common/Persistence/PersistentOutboundRelay.h"
#include "InterfaceOutboundRelay.h"

void 
InterfaceOutboundRelays::Attach(std::shared_ptr<HM::OutboundRelays> outboundRelays)
{
   outbound_relays_ = outboundRelays;
}

STDMETHODIMP 
InterfaceOutboundRelays::get_Count(long *pVal)
{
   try
   {
      if (!outbound_relays_)
         return GetAccessDenied();

      *pVal = outbound_relays_->GetCount();
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP 
InterfaceOutboundRelays::Delete(long Index)
{
   try
   {
      if (!outbound_relays_)
         return GetAccessDenied();

      outbound_relays_->DeleteItem(Index);
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP 
InterfaceOutboundRelays::DeleteByDBID(long DBID)
{
   try
   {
      if (!outbound_relays_)
         return GetAccessDenied();

      outbound_relays_->DeleteItemByDBID(DBID);
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceOutboundRelays::Refresh()
{
   try
   {
      if (!outbound_relays_)
         return GetAccessDenied();

      outbound_relays_->Refresh();
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceOutboundRelays::get_Item(long Index, IInterfaceOutboundRelay **pVal)
{
   try
   {
      if (!outbound_relays_)
         return GetAccessDenied();

      CComObject<InterfaceOutboundRelay>* pRangeInt = new CComObject<InterfaceOutboundRelay>();
      pRangeInt->SetAuthentication(authentication_);
   
      std::shared_ptr<HM::OutboundRelay> pRange = outbound_relays_->GetItem(Index);
   
      if (pRange)
      {
         pRangeInt->AttachItem(pRange);
         pRangeInt->AttachParent(outbound_relays_, true);
         pRangeInt->AddRef();
         *pVal = pRangeInt;
      }
      else
      {
         delete pRangeInt;
         return DISP_E_BADINDEX;  
      }
   
   
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceOutboundRelays::get_ItemByDBID(long DBID, IInterfaceOutboundRelay **pVal)
{
   try
   {
      if (!outbound_relays_)
         return GetAccessDenied();

      CComObject<InterfaceOutboundRelay>* pRangeInt = new CComObject<InterfaceOutboundRelay>();
      pRangeInt->SetAuthentication(authentication_);
   
      std::shared_ptr<HM::OutboundRelay> pRange = outbound_relays_->GetItemByDBID(DBID);
   
      if (pRange)
      {
         pRangeInt->AttachItem(pRange);
         pRangeInt->AttachParent(outbound_relays_, true);
         pRangeInt->AddRef();
         *pVal = pRangeInt;
      }
      else
      {
         delete pRangeInt;
         return DISP_E_BADINDEX;  
      }
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceOutboundRelays::Add(IInterfaceOutboundRelay **pVal)
{
   try
   {
      if (!outbound_relays_)
         return GetAccessDenied();

      if (!outbound_relays_)
         return authentication_->GetAccessDenied();
   
      CComObject<InterfaceOutboundRelay>* pInterfaceRange = new CComObject<InterfaceOutboundRelay>();
      pInterfaceRange->SetAuthentication(authentication_);
   
      std::shared_ptr<HM::OutboundRelay> pRange = std::shared_ptr<HM::OutboundRelay>(new HM::OutboundRelay); 
   
      pInterfaceRange->AttachItem(pRange);
      pInterfaceRange->AttachParent(outbound_relays_, false);
   
      pInterfaceRange->AddRef();
      *pVal = pInterfaceRange;
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceOutboundRelays::get_ItemByName(BSTR sName, IInterfaceOutboundRelay **pVal)
{
   try
   {
      if (!outbound_relays_)
         return GetAccessDenied();

      CComObject<InterfaceOutboundRelay>* pRangeInt = new CComObject<InterfaceOutboundRelay>();
      pRangeInt->SetAuthentication(authentication_);
   
      std::shared_ptr<HM::OutboundRelay> pRange = outbound_relays_->GetItemByName(sName);
   
      if (pRange)
      {
         pRangeInt->AttachItem(pRange);
         pRangeInt->AttachParent(outbound_relays_, true);
         pRangeInt->AddRef();
         *pVal = pRangeInt;
      }
      else
      {
         delete pRangeInt;
         return DISP_E_BADINDEX;  
      }
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}


