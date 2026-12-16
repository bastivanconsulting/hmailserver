// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.IO;
using System.Runtime.InteropServices;
using NUnit.Framework;
using RegressionTests.Shared;

namespace RegressionTests.Infrastructure
{
   [TestFixture]
   public class RemoteBackupAndClusterSettings : TestFixtureBase
   {
      private const string Password = "Correct-Horse_42";

      private hMailServer.BackupSettings _backup;

      [SetUp]
      public new void SetUp()
      {
         _backup = _settings.Backup;
      }

      [TearDown]
      public new void TearDown()
      {
         _backup.RemoteType = 0;
         _backup.AutomaticEnabled = false;
         _backup.RemoteHost = "";
         _backup.RemotePort = 0;
         _backup.RemoteHostKey = "";
      }

      [Test]
      [Description("The password has to be strong, and possible to enter in 7-Zip.")]
      [TestCase("short")]
      [TestCase("With some spaces")]
      [TestCase("With-Quote\"Inside")]
      [TestCase("Accentué-2026-ok")]
      public void UnsuitableEncryptionPasswordsShouldBeRefused(string password)
      {
         Assert.Throws<COMException>(() => _backup.SetEncryptionPassword(password));
      }

      [Test]
      public void EncryptionPasswordShouldBeAccepted()
      {
         _backup.SetEncryptionPassword(Password);
         Assert.IsTrue(_backup.HasEncryptionPassword);
      }

      [Test]
      public void SettingsShouldBeSaved()
      {
         _backup.AutomaticTime = 3 * 60 + 15;
         _backup.RemotePath = "/backup/hmail";
         _backup.RemoteKeepCount = 7;

         hMailServer.BackupSettings settings = _settings.Backup;
         Assert.AreEqual(195, settings.AutomaticTime);
         Assert.AreEqual("/backup/hmail", settings.RemotePath);
         Assert.AreEqual(7, settings.RemoteKeepCount);
      }

      [Test]
      public void TestShouldTellWhyTheServerCanNotBeReached()
      {
         _backup.RemoteType = 1;
         _backup.RemoteHost = "127.0.0.1";
         _backup.RemotePort = TestSetup.GetNextFreePort();

         StringAssert.Contains("connect", _backup.TestRemote().ToLowerInvariant());
      }

      [Test]
      [Description("Nothing is sent to an SFTP server before its key has been approved.")]
      public void SftpShouldRequireAnApprovedKey()
      {
         _backup.RemoteType = 2;
         _backup.RemoteHost = "127.0.0.1";
         _backup.RemotePort = TestSetup.GetNextFreePort();
         _backup.RemoteHostKey = "";

         StringAssert.Contains("has not been approved", _backup.TestRemote());
      }

      [Test]
      public void DecryptingSomethingElseThanABackupShouldFail()
      {
         string directory = Path.Combine(TestSetup.GetSharedTempDirectory(), TestSetup.UniqueString());
         Directory.CreateDirectory(directory);

         try
         {
            string file = Path.Combine(directory, "test.encrypted.7z");
            File.WriteAllText(file, "This is not an archive.");

            Assert.Throws<COMException>(() => _application.BackupManager.DecryptBackup(file, Password));
            Assert.AreEqual(0, Directory.GetDirectories(directory).Length);
         }
         finally
         {
            Directory.Delete(directory, true);
         }
      }

      [Test]
      public void PrivateAddressShouldBeReported()
      {
         hMailServer.Diagnostics diagnostics = _application.Diagnostics;
         string address = diagnostics.ServerCheckIPAddress;

         try
         {
            diagnostics.ServerCheckIPAddress = "192.168.1.10";
            hMailServer.DiagnosticResult result = diagnostics.RunServerCheck().get_Item(0);

            Assert.AreEqual("Public IP address", result.Name);
            Assert.AreEqual(2, result.Status);
         }
         finally
         {
            diagnostics.ServerCheckIPAddress = address;
         }
      }

      [Test]
      public void InvalidClusterPortShouldBeRefused()
      {
         Assert.Throws<COMException>(() => _application.SetCluster(false, "SERVER1", "127.0.0.1", 70000));
      }

      [Test]
      public void BuiltInDatabaseShouldNotBeUsedForACluster()
      {
         if (_application.Database.DatabaseType != hMailServer.eDBtype.hDBTypeMSSQLCE)
            Assert.Ignore("Only concerns the built-in database.");

         Assert.Throws<COMException>(() => _application.SetCluster(true, "SERVER1", "127.0.0.1", 14390));
         Assert.IsFalse(_application.ClusterEnabled);
      }
   }
}
