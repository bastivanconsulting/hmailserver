// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#pragma once

#include "../hMailServer/resource.h"       // main symbols
#include "../hMailServer/hMailServer.h"
#include "COMCollection.h"

namespace HM
{  
   class OutboundRelay;
   class OutboundRelays;
}

class ATL_NO_VTABLE InterfaceOutboundRelay :
   public COMCollectionItem<HM::OutboundRelay, HM::OutboundRelays>,
	public CComObjectRootEx<CComSingleThreadModel>,
	public CComCoClass<InterfaceOutboundRelay, &CLSID_OutboundRelay>,
	public IDispatchImpl<IInterfaceOutboundRelay, &IID_IInterfaceOutboundRelay, &LIBID_hMailServer, /*wMajor =*/ 1, /*wMinor =*/ 0>,
   public HM::COMAuthenticator
{
public:
	InterfaceOutboundRelay()
	{
	}

DECLARE_REGISTRY_RESOURCEID(IDR_INTERFACEOUTBOUNDRELAY)


BEGIN_COM_MAP(InterfaceOutboundRelay)
	COM_INTERFACE_ENTRY(IInterfaceOutboundRelay)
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

   STDMETHOD(Save)();

   STDMETHOD(get_ID)(/*[out, retval]*/ long *pVal);

   STDMETHOD(get_Name)(/*[out, retval]*/ BSTR *pVal);
   STDMETHOD(put_Name)(/*[in]*/ BSTR newVal);

   STDMETHOD(get_Active)(/*[out, retval]*/ VARIANT_BOOL *pVal);
   STDMETHOD(put_Active)(/*[in]*/ VARIANT_BOOL newVal);
   STDMETHOD(get_Priority)(/*[out, retval]*/ long *pVal);
   STDMETHOD(put_Priority)(/*[in]*/ long newVal);
   STDMETHOD(get_HostName)(/*[out, retval]*/ BSTR *pVal);
   STDMETHOD(put_HostName)(/*[in]*/ BSTR newVal);
   STDMETHOD(get_Port)(/*[out, retval]*/ long *pVal);
   STDMETHOD(put_Port)(/*[in]*/ long newVal);
   STDMETHOD(get_ConnectionSecurity)(/*[out, retval]*/ eConnectionSecurity *pVal);
   STDMETHOD(put_ConnectionSecurity)(/*[in]*/ eConnectionSecurity newVal);
   STDMETHOD(get_RequiresAuthentication)(/*[out, retval]*/ VARIANT_BOOL *pVal);
   STDMETHOD(put_RequiresAuthentication)(/*[in]*/ VARIANT_BOOL newVal);
   STDMETHOD(get_Username)(/*[out, retval]*/ BSTR *pVal);
   STDMETHOD(put_Username)(/*[in]*/ BSTR newVal);
   STDMETHOD(SetPassword)(/*[in]*/ BSTR newVal);

   STDMETHOD(Delete)();

};

OBJECT_ENTRY_AUTO(__uuidof(OutboundRelay), InterfaceOutboundRelay)
