// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#pragma once

#include "../hMailServer/resource.h"       // main symbols
#include "../hMailServer/hMailServer.h"

#include "../Common/BO/OutboundRelays.h"

// InterfaceOutboundRelays

class ATL_NO_VTABLE InterfaceOutboundRelays :
	public CComObjectRootEx<CComSingleThreadModel>,
	public CComCoClass<InterfaceOutboundRelays, &CLSID_OutboundRelays>,
	public IDispatchImpl<IInterfaceOutboundRelays, &IID_IInterfaceOutboundRelays, &LIBID_hMailServer, /*wMajor =*/ 1, /*wMinor =*/ 0>,
   public HM::COMAuthenticator
{
public:
	InterfaceOutboundRelays()
	{
	}

DECLARE_REGISTRY_RESOURCEID(IDR_INTERFACEOUTBOUNDRELAYS)


BEGIN_COM_MAP(InterfaceOutboundRelays)
	COM_INTERFACE_ENTRY(IInterfaceOutboundRelays)
	COM_INTERFACE_ENTRY(IDispatch)
END_COM_MAP()



	DECLARE_PROTECT_FINAL_CONSTRUCT()

	HRESULT FinalConstruct()
	{
		return S_OK;
	}

	void FinalRelease()
	{
	}

   STDMETHOD(get_Item)(/*[in]*/ long Index, /*[out, retval]*/ IInterfaceOutboundRelay **pVal);
   STDMETHOD(get_ItemByDBID)(/*[in]*/ long DBID, /*[out, retval]*/ IInterfaceOutboundRelay **pVal);
   STDMETHOD(get_ItemByName)(/*[in]*/ BSTR sName, /*[out, retval]*/ IInterfaceOutboundRelay **pVal);
   STDMETHOD(get_Count)(/*[out, retval]*/ long *pVal);
   STDMETHOD(Delete)(/*[in]*/ long Index);
   STDMETHOD(DeleteByDBID)(/*[in]*/ long DBID);
   STDMETHOD(Refresh)();
   STDMETHOD(Add)(/*[out, retval]*/ IInterfaceOutboundRelay** pVal);

   void Attach(std::shared_ptr<HM::OutboundRelays> pRanges);
private:


   std::shared_ptr<HM::OutboundRelays> outbound_relays_;
};

OBJECT_ENTRY_AUTO(__uuidof(OutboundRelays), InterfaceOutboundRelays)
