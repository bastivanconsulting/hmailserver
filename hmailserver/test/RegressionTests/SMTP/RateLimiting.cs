// Copyright (c) 2010 Martin Knafve / hMailServer.com.
// http://www.hmailserver.com

using System;
using System.Runtime.InteropServices;
using NUnit.Framework;
using RegressionTests.Shared;

namespace RegressionTests.SMTP
{
   [TestFixture]
   public class RateLimiting : TestFixtureBase
   {
      [SetUp]
      public new void SetUp()
      {
         // High enough to not matter, so that each test sets only the limit it is about.
         _settings.SMTPRateLimitConnections = 10000;
         _settings.SMTPRateLimitMessages = 10000;
         _settings.SMTPRateLimitAccountMessages = 10000;
         _settings.SMTPRateLimitAccountRecipients = 10000;

         SingletonProvider<TestSetup>.Instance.AddAccount(_domain, "test@example.test", "test");
         SingletonProvider<TestSetup>.Instance.AddAccount(_domain, "other@example.test", "test");
      }

      [TearDown]
      public void TearDown()
      {
         _settings.SMTPRateLimitEnabled = false;
      }

      // Also clears what earlier tests have been counted for.
      private void EnableRateLimit()
      {
         _settings.SMTPRateLimitEnabled = false;
         _settings.SMTPRateLimitEnabled = true;
      }

      private static string ToBase64(string text)
      {
         return Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(text));
      }

      private static SmtpClientSimulator LogOn(string address)
      {
         string errorMessage;

         var client = new SmtpClientSimulator();
         client.ConnectAndLogon(ToBase64(address), ToBase64("test"), out errorMessage);

         return client;
      }

      private static SmtpClientSimulator ConnectFromNetwork()
      {
         // The limits per IP address do not apply to the loopback address.
         return new SmtpClientSimulator(false, 25, TestSetup.GetLocalIpAddress());
      }

      [Test]
      public void AccountMayNotSendMoreMessagesThanTheLimit()
      {
         _settings.SMTPRateLimitAccountMessages = 2;
         EnableRateLimit();

         var client = LogOn("test@example.test");

         for (var i = 0; i < 2; i++)
         {
            StringAssert.StartsWith("250", client.SendAndReceive("MAIL FROM:<test@example.test>\r\n"));
            StringAssert.StartsWith("250", client.SendAndReceive("RSET\r\n"));
         }

         StringAssert.StartsWith("451", client.SendAndReceive("MAIL FROM:<test@example.test>\r\n"));
         client.Disconnect();

         // A new connection does not help, and neither does another spelling of the user name.
         client = LogOn("TEST@EXAMPLE.TEST");
         StringAssert.StartsWith("451", client.SendAndReceive("MAIL FROM:<test@example.test>\r\n"));
         client.Disconnect();

         client = LogOn("other@example.test");
         StringAssert.StartsWith("250", client.SendAndReceive("MAIL FROM:<other@example.test>\r\n"));
         client.Disconnect();
      }

      [Test]
      public void AccountMayNotSendToMoreRecipientsThanTheLimit()
      {
         _settings.SMTPRateLimitAccountRecipients = 1;
         EnableRateLimit();

         var client = LogOn("test@example.test");

         StringAssert.StartsWith("250", client.SendAndReceive("MAIL FROM:<test@example.test>\r\n"));
         StringAssert.StartsWith("250", client.SendAndReceive("RCPT TO:<test@example.test>\r\n"));
         StringAssert.StartsWith("452", client.SendAndReceive("RCPT TO:<other@example.test>\r\n"));
         client.Disconnect();
      }

      [Test]
      public void UnauthenticatedClientMayNotSendMoreMessagesThanTheLimit()
      {
         _settings.SMTPRateLimitMessages = 1;
         EnableRateLimit();

         var client = ConnectFromNetwork();
         client.Connect();
         client.Receive();

         client.SendAndReceive("EHLO example.com\r\n");
         StringAssert.StartsWith("250", client.SendAndReceive("MAIL FROM:<someone@example.com>\r\n"));
         client.SendAndReceive("RSET\r\n");
         StringAssert.StartsWith("451", client.SendAndReceive("MAIL FROM:<someone@example.com>\r\n"));
         client.Disconnect();
      }

      [Test]
      public void LoopbackIsExemptFromTheLimitsPerAddress()
      {
         _settings.SMTPRateLimitConnections = 1;
         _settings.SMTPRateLimitMessages = 1;
         EnableRateLimit();

         for (var i = 0; i < 3; i++)
            StringAssert.StartsWith("220", new SmtpClientSimulator().GetWelcomeMessage());
      }

      [Test]
      public void NothingIsLimitedWhenDisabled()
      {
         _settings.SMTPRateLimitAccountMessages = 1;
         _settings.SMTPRateLimitEnabled = false;

         var client = LogOn("test@example.test");

         for (var i = 0; i < 3; i++)
         {
            StringAssert.StartsWith("250", client.SendAndReceive("MAIL FROM:<test@example.test>\r\n"));
            StringAssert.StartsWith("250", client.SendAndReceive("RSET\r\n"));
         }

         client.Disconnect();
      }

      [Test]
      public void NegativeLimitsAreRefused()
      {
         Assert.Throws<COMException>(() => _settings.SMTPRateLimitConnections = -1);
      }
   }
}
