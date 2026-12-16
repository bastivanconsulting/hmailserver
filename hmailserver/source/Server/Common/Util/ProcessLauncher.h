// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#pragma once

namespace HM
{
   class ProcessLauncher
   {
   public:
      ProcessLauncher(const String &commandLine, const String &workingDirectory);
      ProcessLauncher(const String &commandLine);
      ~ProcessLauncher(void);

      bool Launch(unsigned int &exitCode);

      void SetErrorLogTimeout(unsigned int milliseconds);

      // Text which the process reads from its standard input. Used for passwords, since
      // everyone on the computer can see a command line.
      void SetInput(const AnsiString &input) {input_ = input; }

   private:

      unsigned int error_log_timeout_;

      String command_line_;
      String working_directory_;
      AnsiString input_;
   };
}