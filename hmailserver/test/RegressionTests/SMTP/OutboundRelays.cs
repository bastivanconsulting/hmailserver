// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Collections.Generic;
using System.Runtime.InteropServices;
using hMailServer;
using NUnit.Framework;
using RegressionTests.Infrastructure;
using RegressionTests.Shared;

namespace RegressionTests.SMTP
{
   [TestFixture]
   public class OutboundRelays : TestFixtureBase
   {
      [SetUp]
      public new void SetUp()
      {
         SingletonProvider<TestSetup>.Instance.AddAccount(_domain, "sender@example.test", "test");
      }

      private OutboundRelay AddRelay(string name, int port, int priority)
      {
         var relay = _settings.OutboundRelays.Add();
         relay.Name = name;
         relay.HostName = "localhost";
         relay.Port = port;
         relay.Priority = priority;
         relay.ConnectionSecurity = eConnectionSecurity.eCSNone;
         relay.Save();
         return relay;
      }

      private static Dictionary<string, int> Accept()
      {
         return new Dictionary<string, int> {["recipient@dummy-example.com"] = 250};
      }

      private static void Send()
      {
         new SmtpClientSimulator().Send("sender@example.test", "recipient@dummy-example.com", "Test", "Relayed body");
      }

      [Test]
      public void MessageIsDeliveredThroughRelay()
      {
         var port = TestSetup.GetNextFreePort();
         using (var server = new SmtpServerSimulator(1, port))
         {
            server.AddRecipientResult(Accept());
            server.StartListen();

            AddRelay("First", port, 10);
            Send();

            server.WaitForCompletion();
            StringAssert.Contains("Relayed body", server.MessageData);
         }

         CustomAsserts.AssertRecipientsInDeliveryQueue(0);
      }

      [Test]
      public void NextRelayIsUsedWhenTheFirstCanNotBeReached()
      {
         // Nothing listens on this port.
         AddRelay("Down", TestSetup.GetNextFreePort(), 1);

         var port = TestSetup.GetNextFreePort();
         using (var server = new SmtpServerSimulator(1, port))
         {
            server.AddRecipientResult(Accept());
            server.StartListen();

            AddRelay("Up", port, 2);
            Send();

            server.WaitForCompletion();
            StringAssert.Contains("Relayed body", server.MessageData);
         }

         CustomAsserts.AssertRecipientsInDeliveryQueue(0);
      }

      [Test]
      [Description("What is wrong with a relay must not make the messages bounce.")]
      public void NextRelayIsUsedWhenTheFirstDoesNotSupportSTARTTLS()
      {
         var firstPort = TestSetup.GetNextFreePort();
         var secondPort = TestSetup.GetNextFreePort();

         using (var first = new SmtpServerSimulator(1, firstPort))
         using (var second = new SmtpServerSimulator(1, secondPort))
         {
            first.AddRecipientResult(Accept());
            first.StartListen();
            second.AddRecipientResult(Accept());
            second.StartListen();

            var relay = AddRelay("No encryption", firstPort, 1);
            relay.ConnectionSecurity = eConnectionSecurity.eCSSTARTTLSRequired;
            relay.Save();

            AddRelay("Working", secondPort, 2);
            Send();

            second.WaitForCompletion();
            StringAssert.Contains("Relayed body", second.MessageData);
         }

         CustomAsserts.AssertRecipientsInDeliveryQueue(0);
      }

      [Test]
      [Description("Someone can remove the offer of STARTTLS to make the server send the password as plain text.")]
      public void PasswordIsNotSentWithoutEncryption()
      {
         var port = TestSetup.GetNextFreePort();

         using (var server = new SmtpServerSimulator(1, port))
         {
            server.AddRecipientResult(Accept());
            server.StartListen();

            var relay = AddRelay("No encryption", port, 1);
            relay.ConnectionSecurity = eConnectionSecurity.eCSSTARTTLSOptional;
            relay.RequiresAuthentication = true;
            relay.Username = "user";
            relay.SetPassword("secret");
            relay.Save();

            Send();

            server.WaitForCompletion();
            Assert.IsTrue(string.IsNullOrEmpty(server.MessageData), server.MessageData);
         }

         var log = LogHandler.ReadCurrentDefaultLog();
         StringAssert.DoesNotContain("AUTH LOGIN", log);
      }

      [Test]
      public void SettingsAreStored()
      {
         var relay = AddRelay("Stored", 2525, 7);
         relay.Active = false;
         relay.RequiresAuthentication = true;
         relay.Username = "user";
         relay.SetPassword("secret");
         relay.Save();

         var relays = _settings.OutboundRelays;
         relays.Refresh();
         var stored = relays.get_ItemByName("Stored");

         Assert.IsFalse(stored.Active);
         Assert.AreEqual(2525, stored.Port);
         Assert.AreEqual(7, stored.Priority);
         Assert.IsTrue(stored.RequiresAuthentication);
         Assert.AreEqual("user", stored.Username);
      }

      [Test]
      public void IncompleteRelayIsRefused()
      {
         var relay = _settings.OutboundRelays.Add();
         relay.Name = "No host";
         Assert.Throws<COMException>(() => relay.Save());
      }
   }
}
