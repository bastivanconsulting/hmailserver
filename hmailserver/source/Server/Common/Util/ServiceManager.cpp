// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#include "stdafx.h"

#include "ServiceManager.h"

#include "../Certificates/AcmeClient.h"

#include <http.h>
#include <sddl.h>

#pragma comment(lib, "httpapi.lib")


#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      // Closes the handle when it goes out of scope.
      class ServiceHandle
      {
      public:
         ServiceHandle(SC_HANDLE handle) : handle_(handle) {}
         ~ServiceHandle() { if (handle_ != NULL) CloseServiceHandle(handle_); }

         ServiceHandle(const ServiceHandle &) = delete;
         ServiceHandle &operator=(const ServiceHandle &) = delete;

         operator SC_HANDLE() const { return handle_; }

      private:
         SC_HANDLE handle_;
      };
   }

   ServiceManager::ServiceManager()
   {

   }

   ServiceManager::~ServiceManager()
   {

   }

   bool
   ServiceManager::RegisterService(const String &ServiceName, const String &ServiceCaption)
   //---------------------------------------------------------------------------//
   // DESCRIPTION:
   // Registers a service with the SCM. (adds the application to the list of services)
   //---------------------------------------------------------------------------//
   {
      // Retrieve the handle for the local service manager.
      ServiceHandle hSCManager(OpenSCManager( NULL, NULL, SC_MANAGER_CREATE_SERVICE | SC_MANAGER_LOCK));

      if (hSCManager == NULL)
      {
         return false;
      }

      // Check whether we already exists.
      if (DoesServiceExist(ServiceName))
      {
         if (!ReconfigureService_(hSCManager, ServiceName))
            return false;
      }
      else
      {
         // Get the path to the currently running executable
         String sPath = "\"" + Application::GetExecutableName() + "\" RunAsService";

         // Check whether we should set the service dependent on MySQL.
         LPCTSTR szServiceDependencies = _T("RPCSS\0\0");

         ServiceHandle hService(CreateService( hSCManager,
                                   ServiceName,
                                   ServiceCaption,
                                   GENERIC_EXECUTE | GENERIC_WRITE | GENERIC_READ,
                                   SERVICE_WIN32_OWN_PROCESS,
                                   SERVICE_AUTO_START,
                                   SERVICE_ERROR_NORMAL,
                                   sPath,
                                   NULL,
                                   NULL,
                                   szServiceDependencies,
                                   NULL,
                                   NULL
                                   ));  


         if (hService == NULL)
         {
            String sErrorMessage;
            sErrorMessage.Format(_T("Description: CreateService failed. (%d)"), GetLastError());
            ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5055, "ServiceManager::RegisterService", sErrorMessage);

            return false;
         }

         // Only done for new services. Existing services keep the account they were
         // installed with, so that upgrades don't lose access to their data.
         ConfigureVirtualServiceAccount_(hService, ServiceName);


      }

      RestartAfterFailure_(hSCManager, ServiceName);

      // Also for existing services, which may have been installed before this was needed.
      ReserveChallengeUrl_(ServiceName);

      return true;
   }

   void
   ServiceManager::RemoveChallengeUrl_()
   {
      HTTPAPI_VERSION version = HTTPAPI_VERSION_2;
      if (HttpInitialize(version, HTTP_INITIALIZE_CONFIG, nullptr) != NO_ERROR)
         return;

      std::wstring url = String(AcmeClient::DefaultChallengeUrl).c_str();

      HTTP_SERVICE_CONFIG_URLACL_SET reservation = {};
      reservation.KeyDesc.pUrlPrefix = &url[0];
      HttpDeleteServiceConfiguration(nullptr, HttpServiceConfigUrlAclInfo, &reservation, sizeof(reservation), nullptr);

      HttpTerminate(HTTP_INITIALIZE_CONFIG, nullptr);
   }

   void
   ServiceManager::ReserveChallengeUrl_(const String &ServiceName)
   //---------------------------------------------------------------------------//
   // DESCRIPTION:
   // Lets the service answer Let's Encrypt on port 80. Only administrators may do
   // that otherwise, and the service normally runs as its own virtual account.
   //---------------------------------------------------------------------------//
   {
      const String sAccountName = _T("NT SERVICE\\") + ServiceName;

      BYTE sid[SECURITY_MAX_SID_SIZE];
      DWORD sid_size = sizeof(sid);
      TCHAR domain[256];
      DWORD domain_size = 256;
      SID_NAME_USE use;
      LPTSTR sid_text = nullptr;

      if (!LookupAccountName(NULL, sAccountName, sid, &sid_size, domain, &domain_size, &use) || !ConvertSidToStringSid(sid, &sid_text))
      {
         String sErrorMessage;
         sErrorMessage.Format(_T("The account %s was not found. (%d)"), sAccountName.c_str(), GetLastError());

         ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5722, "ServiceManager::ReserveChallengeUrl_", sErrorMessage);
         return;
      }

      // GX is the right to listen on the address.
      std::wstring permissions = std::wstring(L"D:(A;;GX;;;") + sid_text + L")(A;;GX;;;SY)(A;;GX;;;BA)";
      LocalFree(sid_text);

      // A reservation can't be changed, only removed and added again.
      RemoveChallengeUrl_();

      HTTPAPI_VERSION version = HTTPAPI_VERSION_2;
      ULONG result = HttpInitialize(version, HTTP_INITIALIZE_CONFIG, nullptr);

      if (result == NO_ERROR)
      {
         std::wstring url = String(AcmeClient::DefaultChallengeUrl).c_str();

         HTTP_SERVICE_CONFIG_URLACL_SET reservation = {};
         reservation.KeyDesc.pUrlPrefix = &url[0];
         reservation.ParamDesc.pStringSecurityDescriptor = &permissions[0];

         result = HttpSetServiceConfiguration(nullptr, HttpServiceConfigUrlAclInfo, &reservation, sizeof(reservation), nullptr);

         HttpTerminate(HTTP_INITIALIZE_CONFIG, nullptr);
      }

      if (result != NO_ERROR)
      {
         String sErrorMessage;
         sErrorMessage.Format(_T("The address for Let's Encrypt could not be reserved. (%d)"), result);

         ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5723, "ServiceManager::ReserveChallengeUrl_", sErrorMessage);
      }
   }

   bool
   ServiceManager::ConfigureVirtualServiceAccount_(SC_HANDLE hService, const String &ServiceName)
   //---------------------------------------------------------------------------//
   // DESCRIPTION:
   // Switches a newly created service to its virtual account, NT SERVICE\<name>.
   // The account belongs to this service alone, so the mail data and the passwords
   // in hMailServer.ini can be restricted to hMailServer.
   // If this fails, the service keeps running as LocalSystem.
   //---------------------------------------------------------------------------//
   {
      // A virtual account requires the service to have an identity of its own.
      SERVICE_SID_INFO sid_info;
      sid_info.dwServiceSidType = SERVICE_SID_TYPE_UNRESTRICTED;

      if (ChangeServiceConfig2(hService, SERVICE_CONFIG_SERVICE_SID_INFO, &sid_info) == 0)
      {
         String sErrorMessage;
         sErrorMessage.Format(_T("ChangeServiceConfig2 failed. (%d)"), GetLastError());

         ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5605, "ServiceManager::ConfigureVirtualServiceAccount_", sErrorMessage);
         return false;
      }

      String sAccountName = _T("NT SERVICE\\") + ServiceName;

      if (ChangeServiceConfig(
               hService,           // handle of service
               SERVICE_NO_CHANGE,  // service type: no change
               SERVICE_NO_CHANGE,  // service start type: no change
               SERVICE_NO_CHANGE,  // error control: no change
               NULL,               // binary path: no change
               NULL,               // load order group: no change
               NULL,               // tag ID: no change
               NULL,               // dependencies: no change
               sAccountName,       // account name changed
               NULL,               // password: virtual accounts have none
               NULL) == 0)         // display name: no change
      {
         String sErrorMessage;
         sErrorMessage.Format(_T("ChangeServiceConfig failed. (%d)"), GetLastError());

         ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5606, "ServiceManager::ConfigureVirtualServiceAccount_", sErrorMessage);
         return false;
      }

      return true;
   }

   bool
   ServiceManager::ReconfigureService_(SC_HANDLE hSCManager, const String &ServiceName)
   //---------------------------------------------------------------------------//
   // DESCRIPTION:
   // Updates an existing hMailServer service.
   //---------------------------------------------------------------------------//
   {
      // Retrieve the handle for the service.
      ServiceHandle hService(OpenService( hSCManager, ServiceName,  SERVICE_QUERY_CONFIG | SERVICE_CHANGE_CONFIG));

      
      SC_LOCK sclLock = LockServiceDatabase(hSCManager); 

      if (sclLock == NULL)
      {
         ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5056, "ServiceManager::ReconfigureService_", "Failed to obtain lock on service database.");

         return false;
      }

      // Update the path to the executable
      String sPath = "\"" + Application::GetExecutableName() + "\" RunAsService";

      if (ChangeServiceConfig(
               hService,        // handle of service 
               SERVICE_NO_CHANGE , // service type: no change 
               SERVICE_NO_CHANGE, // service start type no change
               SERVICE_NO_CHANGE, // error control: no change 
               sPath,            // binary path changed
               NULL,              // load order group: no change 
               NULL,              // tag ID: no change 
               NULL,              // dependencies: no change 
               NULL,              // account name: no change 
               NULL,              // password: no change 
               NULL) == 0)             // display name: no change
      {
         String sErrorMessage;
         sErrorMessage.Format(_T("ChangeServiceConfig failed. (%d)"), GetLastError());

         ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5057, "ServiceManager::ReconfigureService_", sErrorMessage);

         UnlockServiceDatabase(sclLock);
         return false;
      }

      // Unlock and release.

      UnlockServiceDatabase(sclLock); 


      return true;
   }

   void
   ServiceManager::RestartAfterFailure_(SC_HANDLE hSCManager, const String &ServiceName)
   //---------------------------------------------------------------------------//
   // DESCRIPTION:
   // Lets Windows start the service again if it ends unexpectedly. Nothing is changed
   // if the administrator has already chosen what should happen.
   //---------------------------------------------------------------------------//
   {
      ServiceHandle hService(OpenService(hSCManager, ServiceName, SERVICE_QUERY_CONFIG | SERVICE_CHANGE_CONFIG | SERVICE_START));
      if (hService == NULL)
         return;

      BYTE buffer[8192] = {};
      DWORD size = 0;
      if (!QueryServiceConfig2(hService, SERVICE_CONFIG_FAILURE_ACTIONS, buffer, sizeof(buffer), &size) ||
          reinterpret_cast<SERVICE_FAILURE_ACTIONS *>(buffer)->cActions > 0)
         return;

      SC_ACTION restart = {SC_ACTION_RESTART, 10 * 1000};

      SERVICE_FAILURE_ACTIONS actions = {};
      actions.dwResetPeriod = 24 * 60 * 60;
      actions.cActions = 1;
      actions.lpsaActions = &restart;

      ChangeServiceConfig2(hService, SERVICE_CONFIG_FAILURE_ACTIONS, &actions);
   }

   void
   ServiceManager::MakeDependentOn(const String &ServiceName)
   //---------------------------------------------------------------------------//
   // DESCRIPTION:
   // Makes hMailServer dependent on RPCSS and ServiceName
   //---------------------------------------------------------------------------//
   {
      // Retrieve the handle for the local service manager.
      ServiceHandle hSCManager(OpenSCManager( NULL, NULL, SC_MANAGER_CREATE_SERVICE | SC_MANAGER_LOCK));

      // Retrieve the handle for the service.
      ServiceHandle hService(OpenService( hSCManager, _T("hMailServer"), SERVICE_CHANGE_CONFIG ));

      SC_LOCK sclLock = LockServiceDatabase(hSCManager); 

      if (sclLock == NULL)
      {
         return;
      }

      // Create null-terminated list of services hMailServer depends on.
      int iLength = ServiceName.GetLength() + 8;

      TCHAR * lpDependent = new TCHAR[iLength];
      int memSize = iLength * sizeof(TCHAR);

      memset(lpDependent, 0, memSize);

      _tcscpy_s(lpDependent, iLength, _T("RPCSS"));
      _tcscpy_s(lpDependent + 6, iLength-6, ServiceName);
      
      int iRet = ChangeServiceConfig( 
         hService,        // handle of service 
         SERVICE_NO_CHANGE, // service type: no change 
         SERVICE_NO_CHANGE, // service start type no change
         SERVICE_NO_CHANGE, // error control: no change 
         NULL,            // binary path changed
         NULL,              // load order group: no change 
         NULL,              // tag ID: no change 
         lpDependent,      // dependencies: no change 
         NULL,              // account name: no change 
         NULL,              // password: no change 
         NULL);             // display name: no change


      UnlockServiceDatabase(sclLock); 

      delete [] lpDependent;
   }

   bool
   ServiceManager::UnregisterService(const String &ServiceName)
   //---------------------------------------------------------------------------()
   // DESCRIPTION:
   // Deregisters a service. (removes the service from the list of services)
   //---------------------------------------------------------------------------()
   {
      // Retrieve the handle for the local service manager.
      ServiceHandle hSCManager(OpenSCManager( NULL, NULL, SC_MANAGER_CREATE_SERVICE ));

      // Retrieve the handle for the service.
      ServiceHandle hService(OpenService( hSCManager, ServiceName, SERVICE_ALL_ACCESS ));

      if (!hService)
      {
         return false;
      }

      DeleteService(hService);

      RemoveChallengeUrl_();


      return 0;
   }

   bool
   ServiceManager::StartServiceOnLocalComputer(const String &ServiceName)
   //---------------------------------------------------------------------------()
   // DESCRIPTION:
   // Starts the service with name ServiceName on the local computer.
   //---------------------------------------------------------------------------()
   {
      // Retrieve the handle for the local service manager.
      ServiceHandle hSCManager(OpenSCManager( NULL, NULL, SC_MANAGER_CONNECT ));
 
      // Retrieve the handle for the service.
      ServiceHandle hService(OpenService( hSCManager, ServiceName, SERVICE_START ));
   
      BOOL bResult = StartService(hService, 0, NULL);


      if (bResult)
         return true;
      else
         return false;

   }

   bool
   ServiceManager::StopServiceOnLocalComputer(const String &ServiceName)
   //---------------------------------------------------------------------------()
   // DESCRIPTION:
   // Stops the service with name ServiceName on the local computer.
   //---------------------------------------------------------------------------()
   {
      // Retrieve the handle for the local service manager.
      ServiceHandle hSCManager(OpenSCManager( NULL, NULL, SC_MANAGER_CONNECT ));
 
      // Retrieve the handle for the service.
      ServiceHandle hService(OpenService( hSCManager, ServiceName, SERVICE_STOP ));
   
      SERVICE_STATUS ssStatus;
      BOOL bResult = ::ControlService(hService, SERVICE_CONTROL_STOP, &ssStatus);


      if (bResult)
         return true;
      else
         return false;

   }

   bool
   ServiceManager::UserControlService(const String &ServiceName, DWORD OpCode)
   {
      // Retrieve the handle for the local service manager.
      ServiceHandle hSCManager(OpenSCManager( NULL, NULL, SC_MANAGER_CONNECT ));

      if (hSCManager == NULL)
      {
         int err = GetLastError();
         switch (err)
         {
            case ERROR_ACCESS_DENIED:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5059, "ServiceManager::UserControlService", "OpenSCManager failed. The requested access was denied.");
               return false;
            case ERROR_DATABASE_DOES_NOT_EXIST:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5096, "ServiceManager::UserControlService", "OpenSCManager failed. The specified database does not exist.");
               return false;
            case ERROR_INVALID_PARAMETER:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5061, "ServiceManager::UserControlService", "OpenSCManager failed. A specified parameter is invalid.");
               return false;
         }

      }
 


      // Retrieve the handle for the service.
      ServiceHandle hService(OpenService( hSCManager, ServiceName, SERVICE_USER_DEFINED_CONTROL ));

      if (hService == NULL)
      {
         int err = GetLastError();

         switch (err)
         {
            case ERROR_ACCESS_DENIED:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5062, "ServiceManager::UserControlService", "OpenService failed. The specified service control manager database handle does not have access to the service.");
               return false;
            case ERROR_INVALID_HANDLE:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5063, "ServiceManager::UserControlService", "OpenService failed. The specified handle is invalid.");
               return false;
            case ERROR_INVALID_NAME:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5064, "ServiceManager::UserControlService", "OpenService failed. The specified service name is invalid.");
               return false;
            case ERROR_SERVICE_DOES_NOT_EXIST:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5065, "ServiceManager::UserControlService", "OpenService failed. The specified service does not exist.");
               return false;
         }
      }

   

      // Thell the thserver what to to
      SERVICE_STATUS ssStatus;
      BOOL bResult = ControlService(hService, OpCode, &ssStatus);


      if (bResult != 0)
      {
         int err = GetLastError();

         switch (err)
         {
            case ERROR_ACCESS_DENIED:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5066, "ServiceManager::ControlService", "ControlService failed. The specified handle was not opened with the necessary access.");
               return false;
            case ERROR_DEPENDENT_SERVICES_RUNNING:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5067, "ServiceManager::ControlService", "ControlService failed. The service cannot be stopped because other running services are dependent on it.");
               return false;
            case ERROR_INVALID_HANDLE:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5068, "ServiceManager::ControlService", "ControlService failed. The specified handle was not obtained using CreateService or OpenService, or the handle is no longer valid.");
               return false;
            case ERROR_INVALID_PARAMETER:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5069, "ServiceManager::ControlService", "ControlService failed. The requested control code is undefined.");
               return false;
            case ERROR_INVALID_SERVICE_CONTROL:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5070, "ServiceManager::ControlService", "ControlService failed. The requested control code is not valid, or it is unacceptable to the service.");
               return false;
            case ERROR_SERVICE_CANNOT_ACCEPT_CTRL:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5071, "ServiceManager::ControlService", "ControlService failed. The requested control code cannot be sent to the service because the state of the service is SERVICE_STOPPED, SERVICE_START_PENDING, or SERVICE_STOP_PENDING.");
               return false;
            case ERROR_SERVICE_NOT_ACTIVE:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5072, "ServiceManager::ControlService", "ControlService failed. The service has not been started.");
               return false;
            case ERROR_SERVICE_REQUEST_TIMEOUT:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5073, "ServiceManager::ControlService", "ControlService failed. The process for the service was started, but it did not call StartServiceCtrlDispatcher, or the thread that called StartServiceCtrlDispatcher may be blocked in a control handler function.");
               return false;
            case ERROR_SHUTDOWN_IN_PROGRESS:
               ErrorManager::Instance()->ReportError(ErrorManager::Medium, 5074, "ServiceManager::ControlService", "ControlService failed. The system is shutting down.");
               return false;
         }
      }



      if (bResult)
         return true;
      else
         return false;
   }

   SERVICE_STATUS
   ServiceManager::GetServiceStatus(const String &ServiceName)
   //---------------------------------------------------------------------------()
   // DESCRIPTION:
   // Stops the service with name ServiceName on the local computer.
   //---------------------------------------------------------------------------()
   {
      // Retrieve the handle for the local service manager.
      ServiceHandle hSCManager(OpenSCManager( NULL, NULL, GENERIC_READ ));
 
      // Retrieve the handle for the service.
      ServiceHandle hService(OpenService( hSCManager, ServiceName, SERVICE_QUERY_STATUS ));
   
      SERVICE_STATUS Status;
      BOOL bResult = QueryServiceStatus(hService, &Status);

      int e = GetLastError();


      return Status;

   }

   bool
   ServiceManager::DoesServiceExist(const String &ServiceName)
   {
      // Retrieve the handle for the local service manager.
      ServiceHandle hSCManager(OpenSCManager( NULL, NULL, GENERIC_READ ));
 
      // Retrieve the handle for the service.
      ServiceHandle hService(OpenService( hSCManager, ServiceName, SERVICE_QUERY_STATUS ));
      

      if (hService == NULL)
         return false;
      else
         return true;
   }

}
