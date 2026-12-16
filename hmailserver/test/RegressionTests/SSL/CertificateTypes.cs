// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

using System;
using System.IO;
using System.Runtime.InteropServices;
using hMailServer;
using NUnit.Framework;
using RegressionTests.Infrastructure;
using RegressionTests.Shared;

namespace RegressionTests.SSL
{
   [TestFixture]
   public class CertificateTypes : TestFixtureBase
   {
      [Test]
      [Description("Test that loading a private key with password does not hang")]
      public void SetupSSLCertificateWithPassword()
      {
         var sslPath = Path.Combine(SslSetup.GetSslCertPath(), "WithPassword");

         var sslCertificate = _application.Settings.SSLCertificates.Add();
         sslCertificate.Name = "Example";
         sslCertificate.CertificateFile = sslPath + "\\server.crt";
         sslCertificate.PrivateKeyFile = sslPath + "\\server.key";
         sslCertificate.Save();

         var port = _application.Settings.TCPIPPorts.Add();
         port.Address = "0.0.0.0";
         port.PortNumber = 251;
         port.UseSSL = true;
         port.SSLCertificateID = sslCertificate.ID;
         port.Protocol = eSessionType.eSTSMTP;
         port.Save();

         _application.Stop();
         _application.Start();

         CustomAsserts.AssertReportedError("The private key file has a password. hMailServer does not support this.",
            "Failed to load private key file.");

         SingletonProvider<TestSetup>.Instance.PerformBasicSetup();
      }

      [Test]
      [Description("Test that the server can create and use a self-signed certificate")]
      public void CreateSelfSignedCertificate()
      {
         var sslCertificate = _application.Settings.SSLCertificates.Add();
         sslCertificate.CreateSelfSigned("Mail.Example.com, smtp.example.com");
         sslCertificate.Save();

         Assert.IsTrue(File.Exists(sslCertificate.CertificateFile));
         Assert.AreEqual(sslCertificate.CertificateFile, sslCertificate.PrivateKeyFile);
         Assert.IsFalse(sslCertificate.IsRenewedAutomatically);
         Assert.Greater(DateTime.Parse(sslCertificate.ExpiryDate), DateTime.UtcNow.AddDays(800));

         var port = _application.Settings.TCPIPPorts.Add();
         port.Address = "0.0.0.0";
         port.PortNumber = 251;
         port.ConnectionSecurity = eConnectionSecurity.eCSTLS;
         port.SSLCertificateID = sslCertificate.ID;
         port.Protocol = eSessionType.eSTSMTP;
         port.Save();

         _application.Stop();
         _application.Start();

         var connection = new TcpConnection(true);
         Assert.IsTrue(connection.Connect(251));
         connection.Disconnect();

         SingletonProvider<TestSetup>.Instance.PerformBasicSetup();
      }

      [TestCase("")]
      [TestCase("localhost")]
      [TestCase("*.example.com")]
      [TestCase("192.0.2.1")]
      [TestCase("../example.com")]
      public void CertificatesAreNotCreatedForInvalidHostNames(string hostName)
      {
         var sslCertificate = _application.Settings.SSLCertificates.Add();

         Assert.Throws<COMException>(() => sslCertificate.CreateSelfSigned(hostName));
         Assert.Throws<COMException>(() => sslCertificate.RequestFromLetsEncrypt(hostName, true));
      }

      [Test]
      public void LetsEncryptRequiresAcceptedTerms()
      {
         var sslCertificate = _application.Settings.SSLCertificates.Add();

         Assert.Throws<COMException>(() => sslCertificate.RequestFromLetsEncrypt("mail.example.com", false));
      }
   }
}