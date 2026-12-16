// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#include "stdafx.h"

#include "LocalIPAddresses.h"
#include "../BO/TCPIPPorts.h"

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{

   LocalIPAddresses::LocalIPAddresses()
   {
      
   }

   LocalIPAddresses::~LocalIPAddresses()
   {

   }

   void
   LocalIPAddresses::LoadIPAddresses()
   {
      local_ports_.clear();

      std::vector<IPAddress> localAddresses;

      boost::system::error_code error;
      std::string name = boost::asio::ip::host_name(error);

      if (!error)
      {
         boost::asio::io_context io_context;
         boost::asio::ip::tcp::resolver resolver(io_context);

         for (const auto &entry : resolver.resolve(boost::asio::ip::tcp::v4(), name, "", error))
            localAddresses.push_back(IPAddress(entry.endpoint().address()));
      }

      std::shared_ptr<TCPIPPorts> pTCPIPPorts = Configuration::Instance()->GetTCPIPPorts();

      const std::vector<std::shared_ptr<TCPIPPort> > vecTCPIPPorts = pTCPIPPorts->GetSnapshot();

      std::vector<std::shared_ptr<TCPIPPort> >::const_iterator iter = vecTCPIPPorts.begin();
      std::vector<std::shared_ptr<TCPIPPort> >::const_iterator iterEnd = vecTCPIPPorts.end();
      for (; iter != iterEnd; iter++)
      {
         std::shared_ptr<TCPIPPort> pTCPIPPort = (*iter);

         if (pTCPIPPort->GetAddress().IsAny())
         {
            int portNumber = pTCPIPPort->GetPortNumber();
            auto iter = localAddresses.begin(); 
            auto iterEnd = localAddresses.end();

            for (; iter != iterEnd; iter++)
            {
               IPAddress address = (*iter);

               local_ports_.push_back(std::make_pair(address, portNumber));

               local_ports_.push_back(std::make_pair(IPAddress(), portNumber));
            }
         }
         else
         {
            local_ports_.push_back(std::make_pair(pTCPIPPort->GetAddress(), pTCPIPPort->GetPortNumber()));
         }
      }

      
   }

   bool 
   LocalIPAddresses::IsLocalIPAddress(const IPAddress &address)
   {
      auto iter = local_ports_.begin();
      auto iterEnd = local_ports_.end();

      for (; iter != iterEnd; iter++)
      {
         IPAddress usedAddress = (*iter).first;

         if (usedAddress == address)
            return true;
      }

      return false;
   }

   bool 
   LocalIPAddresses::IsLocalPort(const IPAddress &address, int port)
   {
      auto iter = local_ports_.begin();
      auto iterEnd = local_ports_.end();

      bool loopbackAddress = IsWithinLoopbackRange(address);

      for (; iter != iterEnd; iter++)
      {
         IPAddress usedAddress = (*iter).first;
         unsigned long usedPort = (*iter).second;
       
         if (loopbackAddress)
         {
            if (usedAddress.IsAny() && usedPort == port)
               return true;
         }
         else
         {
            if (usedAddress == address && usedPort == port)
               return true;
         }

      }

      return false;
   }
   
   bool
   LocalIPAddresses::IsWithinLoopbackRange(const IPAddress &address)
   {
      if (address.GetType() == IPAddress::IPV4)
      {
         unsigned __int64 longAddress = address.GetAddress1();
      
         // 127.0.0.1 - 127.255.255.255
         if (longAddress >= 2130706433 && longAddress <= 2147483647)
            return true;
         else
            return false;
      }
      else if (address.GetType() == IPAddress::IPV6)
      {
         if (address.GetAddress1() == 0 && address.GetAddress2() == 1)
            return true;
         else
            return false;
      }

      return true;
      

      /*

         */
   }

   // TESTER
   void LocalIPAddressesTester::Test()
   {
      
   }

}
