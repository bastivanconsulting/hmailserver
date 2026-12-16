// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#include "stdafx.h"
#include "COMError.h"
#include "InterfaceSSLCertificate.h"

#include "../Common/Persistence/PersistentSSLCertificate.h"
#include "../Common/BO/SSLCertificate.h"
#include "../Common/Certificates/CertificateManager.h"

// InterfaceSSLCertificate

STDMETHODIMP 
InterfaceSSLCertificate::Save()
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();
   
      if (HM::PersistentSSLCertificate::SaveObject(object_))
      {
         // Add to parent collection
         AddToParentCollection();

         // The file can have been replaced, so it's read again even if its name is the same.
         HM::CertificateManager::ReloadCertificates();
      }
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::Delete()
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();
   
      if (!parent_collection_)
         return HM::PersistentSSLCertificate::DeleteObject(object_) ? S_OK : S_FALSE;
   
      parent_collection_->DeleteItemByDBID(object_->GetID());
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::get_ID(long *pVal)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      *pVal = (long) object_->GetID();
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::put_Name(BSTR newVal)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      object_->SetName(newVal);
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::get_Name(BSTR *pVal)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      *pVal = object_->GetName().AllocSysString();
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::put_CertificateFile(BSTR newVal)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      object_->SetCertificateFile(newVal);
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::get_CertificateFile(BSTR *pVal)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      *pVal = object_->GetCertificateFile().AllocSysString();
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::put_PrivateKeyFile(BSTR newVal)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      object_->SetPrivateKeyFile(newVal);
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::get_PrivateKeyFile(BSTR *pVal)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      *pVal = object_->GetPrivateKeyFile().AllocSysString();
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

void
InterfaceSSLCertificate::SetFile_(const HM::String &host_names, const HM::String &file_name)
{
   if (object_->GetName().IsEmpty())
      object_->SetName(host_names);

   // The file contains both the certificate and the key.
   object_->SetCertificateFile(file_name);
   object_->SetPrivateKeyFile(file_name);
}

STDMETHODIMP InterfaceSSLCertificate::CreateSelfSigned(BSTR HostNames)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      SetFile_(HostNames, HM::CertificateManager::CreateSelfSigned(HostNames));

      return S_OK;
   }
   catch (const std::exception &error)
   {
      return COMError::GenerateError(HM::String(error.what()));
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::RequestFromLetsEncrypt(BSTR HostNames, VARIANT_BOOL AcceptTermsOfService)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      if (!authentication_->GetIsServerAdmin())
         return authentication_->GetAccessDenied();

      if (AcceptTermsOfService != VARIANT_TRUE)
         return COMError::GenerateError("The terms of service of Let's Encrypt have to be accepted.");

      SetFile_(HostNames, HM::CertificateManager::RequestFromLetsEncrypt(HostNames));

      return S_OK;
   }
   catch (const std::exception &error)
   {
      return COMError::GenerateError(HM::String(error.what()));
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::get_ExpiryDate(BSTR *pVal)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      *pVal = HM::CertificateManager::GetExpiryDate(object_->GetCertificateFile()).AllocSysString();
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceSSLCertificate::get_IsRenewedAutomatically(VARIANT_BOOL *pVal)
{
   try
   {
      if (!object_)
         return GetAccessDenied();

      *pVal = HM::CertificateManager::IsFromLetsEncrypt(object_->GetCertificateFile()) ? VARIANT_TRUE : VARIANT_FALSE;
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}
