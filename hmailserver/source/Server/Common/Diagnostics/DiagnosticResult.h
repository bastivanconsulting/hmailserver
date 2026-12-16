// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#pragma once

namespace HM
{

   class DiagnosticResult
   {
   public:
      
      enum Status
      {
         Good = 0,
         Warning = 1,
         Error = 2,
         // The check could not be made.
         Unknown = 3
      };

      DiagnosticResult(String name, String description, bool Success, String Details);
      DiagnosticResult();

      void SetName(const String &name) {name_ = name;}
      void SetDescription(const String &description) {description_ = description;}
      void SetDetails(const String &details) {details_ = details;}
      void SetSuccess(bool success) {success_ = success;}

      void SetStatus(Status status) {status_ = status;}
      Status GetStatus() const {return status_;}

      String GetName() const 
      {
         return name_;
      }

      String GetDescription() const
      {
         return description_;
      }

      String GetDetails() const
      {
         return details_;
      }

      bool GetSuccess() const
      {
         return success_;
      }

   private:
      
      String name_;
      String description_;
      bool success_;
      Status status_;
      String details_;

   };


}
