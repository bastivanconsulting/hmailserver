// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#pragma once

#include "../hMailServer/resource.h"       // main symbols
#include "../hMailServer/hMailServer.h"

namespace HM
{
   class Configuration;
   class IniFileSettings;
}

class ATL_NO_VTABLE InterfaceBackupSettings : 
	public CComObjectRootEx<CComSingleThreadModel>,
	public CComCoClass<InterfaceBackupSettings, &CLSID_BackupSettings>,
	public IDispatchImpl<IInterfaceBackupSettings, &IID_IInterfaceBackupSettings, &LIBID_hMailServer, /*wMajor =*/ 1, /*wMinor =*/ 0>,
   public HM::COMAuthenticator
{
public:
   InterfaceBackupSettings();


   bool LoadSettings();

DECLARE_REGISTRY_RESOURCEID(IDR_INTERFACEBACKUPSETTINGS)


BEGIN_COM_MAP(InterfaceBackupSettings)
	COM_INTERFACE_ENTRY(IInterfaceBackupSettings)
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

public:
   STDMETHOD(get_Destination)(/*[out, retval]*/ BSTR *pVal);
   STDMETHOD(put_Destination)(/*[in]*/ BSTR newVal);

   STDMETHOD(get_LogFile)(/*[out, retval]*/ BSTR *pVal);

   STDMETHOD(get_BackupSettings)(/*[out, retval]*/ VARIANT_BOOL *pVal);
   STDMETHOD(put_BackupSettings)(/*[in]*/ VARIANT_BOOL newVal);
   STDMETHOD(get_BackupDomains)(/*[out, retval]*/ VARIANT_BOOL *pVal);
   STDMETHOD(put_BackupDomains)(/*[in]*/ VARIANT_BOOL newVal);
   STDMETHOD(get_BackupMessages)(/*[out, retval]*/ VARIANT_BOOL *pVal);
   STDMETHOD(put_BackupMessages)(/*[in]*/ VARIANT_BOOL newVal);
   STDMETHOD(get_CompressDestinationFiles)(/*[out, retval]*/ VARIANT_BOOL *pVal);
   STDMETHOD(put_CompressDestinationFiles)(/*[in]*/ VARIANT_BOOL newVal);

   STDMETHOD(get_AutomaticEnabled)(VARIANT_BOOL *pVal);
   STDMETHOD(put_AutomaticEnabled)(VARIANT_BOOL newVal);
   STDMETHOD(get_AutomaticTime)(long *pVal);
   STDMETHOD(put_AutomaticTime)(long newVal);
   STDMETHOD(get_RemoteType)(long *pVal);
   STDMETHOD(put_RemoteType)(long newVal);
   STDMETHOD(get_RemoteHost)(BSTR *pVal);
   STDMETHOD(put_RemoteHost)(BSTR newVal);
   STDMETHOD(get_RemotePort)(long *pVal);
   STDMETHOD(put_RemotePort)(long newVal);
   STDMETHOD(get_RemotePath)(BSTR *pVal);
   STDMETHOD(put_RemotePath)(BSTR newVal);
   STDMETHOD(get_RemoteSecurity)(long *pVal);
   STDMETHOD(put_RemoteSecurity)(long newVal);
   STDMETHOD(get_RemoteUsername)(BSTR *pVal);
   STDMETHOD(put_RemoteUsername)(BSTR newVal);
   STDMETHOD(get_RemoteKeyFile)(BSTR *pVal);
   STDMETHOD(put_RemoteKeyFile)(BSTR newVal);
   STDMETHOD(get_RemoteHostKey)(BSTR *pVal);
   STDMETHOD(put_RemoteHostKey)(BSTR newVal);
   STDMETHOD(get_RemoteBucket)(BSTR *pVal);
   STDMETHOD(put_RemoteBucket)(BSTR newVal);
   STDMETHOD(get_RemoteRegion)(BSTR *pVal);
   STDMETHOD(put_RemoteRegion)(BSTR newVal);
   STDMETHOD(get_RemoteKeepCount)(long *pVal);
   STDMETHOD(put_RemoteKeepCount)(long newVal);
   STDMETHOD(get_RemoteStatus)(BSTR *pVal);
   STDMETHOD(SetRemotePassword)(BSTR newVal);
   STDMETHOD(SetEncryptionPassword)(BSTR newVal);
   STDMETHOD(get_HasEncryptionPassword)(VARIANT_BOOL *pVal);
   STDMETHOD(TestRemote)(BSTR *pVal);
   STDMETHOD(GetRemoteHostKey)(BSTR *pVal);

private:

   HM::Configuration* config_;
   HM::IniFileSettings* ini_file_settings_;

};

OBJECT_ENTRY_AUTO(__uuidof(BackupSettings), InterfaceBackupSettings)
