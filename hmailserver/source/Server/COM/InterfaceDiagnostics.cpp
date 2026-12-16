// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#include "stdafx.h"
#include "COMError.h"
#include "InterfaceDiagnostics.h"
#include "InterfaceDiagnosticResults.h"

#include "../Common/Application/PropertySet.h"
#include "../Common/Diagnostics/ServerCheck.h"


// InterfaceDiagnostics

STDMETHODIMP InterfaceDiagnostics::PerformTests(IInterfaceDiagnosticResults **pVal)
{
   try
   {
      if (!authentication_)
         return GetAccessDenied();

      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();
   
      HM::String str;
      
      std::vector<HM::DiagnosticResult> results = diagnostics_.PerformTests();
      
      CComObject<InterfaceDiagnosticResults>* pResult = new CComObject<InterfaceDiagnosticResults>();
      pResult->SetAuthentication(authentication_);
      pResult->AttachResults(results);
      pResult->AddRef();
      *pVal = pResult;
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceDiagnostics::get_LocalDomainName(BSTR *pVal)
{
   try
   {
      if (!authentication_)
         return GetAccessDenied();

      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();
   
      *pVal = diagnostics_.GetLocalDomain().AllocSysString();
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceDiagnostics::put_LocalDomainName(BSTR newVal)
{
   try
   {
      if (!authentication_)
         return GetAccessDenied();

      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();
   
      HM::String localDomainName = newVal;
      diagnostics_.SetLocalDomain(localDomainName);
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceDiagnostics::get_TestDomainName(BSTR *pVal)
{
   try
   {
      if (!authentication_)
         return GetAccessDenied();

      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();
   
      *pVal = diagnostics_.GetTestDomain().AllocSysString();
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceDiagnostics::put_TestDomainName(BSTR newVal)
{
   try
   {
      if (!authentication_)
         return GetAccessDenied();

      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();
   
      HM::String TestDomainName = newVal;
      diagnostics_.SetTestDomain(TestDomainName);
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceDiagnostics::get_ServerCheckHours(long *pVal)
{
   return COMError::Guard("InterfaceDiagnostics::get_ServerCheckHours", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetLong(PROPERTY_SERVERCHECK_HOURS);
      return S_OK;
   });
}

STDMETHODIMP InterfaceDiagnostics::put_ServerCheckHours(long newVal)
{
   return COMError::Guard("InterfaceDiagnostics::put_ServerCheckHours", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetLong(PROPERTY_SERVERCHECK_HOURS, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceDiagnostics::get_ServerCheckIPAddress(BSTR *pVal)
{
   return COMError::Guard("InterfaceDiagnostics::get_ServerCheckIPAddress", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetString(PROPERTY_SERVERCHECK_IPADDRESS).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceDiagnostics::put_ServerCheckIPAddress(BSTR newVal)
{
   return COMError::Guard("InterfaceDiagnostics::put_ServerCheckIPAddress", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetString(PROPERTY_SERVERCHECK_IPADDRESS, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceDiagnostics::get_ServerCheckIPService(BSTR *pVal)
{
   return COMError::Guard("InterfaceDiagnostics::get_ServerCheckIPService", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetString(PROPERTY_SERVERCHECK_IPSERVICE).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceDiagnostics::put_ServerCheckIPService(BSTR newVal)
{
   return COMError::Guard("InterfaceDiagnostics::put_ServerCheckIPService", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetString(PROPERTY_SERVERCHECK_IPSERVICE, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceDiagnostics::get_ServerCheckBlacklists(BSTR *pVal)
{
   return COMError::Guard("InterfaceDiagnostics::get_ServerCheckBlacklists", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetString(PROPERTY_SERVERCHECK_BLACKLISTS).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceDiagnostics::put_ServerCheckBlacklists(BSTR newVal)
{
   return COMError::Guard("InterfaceDiagnostics::put_ServerCheckBlacklists", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetString(PROPERTY_SERVERCHECK_BLACKLISTS, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceDiagnostics::RunServerCheck(IInterfaceDiagnosticResults **pVal)
{
   return COMError::Guard("InterfaceDiagnostics::RunServerCheck", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      HM::ServerCheck::Run();

      CComObject<InterfaceDiagnosticResults>* pResult = new CComObject<InterfaceDiagnosticResults>();
      pResult->SetAuthentication(authentication_);
      pResult->AttachResults(HM::ServerCheck::GetLastResults());
      pResult->AddRef();
      *pVal = pResult;
      return S_OK;
   });
}

STDMETHODIMP InterfaceDiagnostics::get_ServerCheckResults(IInterfaceDiagnosticResults **pVal)
{
   return COMError::Guard("InterfaceDiagnostics::get_ServerCheckResults", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      CComObject<InterfaceDiagnosticResults>* pResult = new CComObject<InterfaceDiagnosticResults>();
      pResult->SetAuthentication(authentication_);
      pResult->AttachResults(HM::ServerCheck::GetLastResults());
      pResult->AddRef();
      *pVal = pResult;
      return S_OK;
   });
}

STDMETHODIMP InterfaceDiagnostics::get_ServerCheckTime(BSTR *pVal)
{
   return COMError::Guard("InterfaceDiagnostics::get_ServerCheckTime", [&]() -> HRESULT
   {
      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      *pVal = HM::ServerCheck::GetLastRunTime().AllocSysString();
      return S_OK;
   });
}
