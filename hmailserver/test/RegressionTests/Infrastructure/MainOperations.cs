// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

using NUnit.Framework;
using RegressionTests.Shared;

namespace RegressionTests.Infrastructure
{
   [TestFixture]
   public class MainOperations : TestFixtureBase
   {
      [SetUp]
      public void Setup()
      {
         SingletonProvider<TestSetup>.Instance.PerformBasicSetup();
      }

      [Test]
      public void RestartServer()
      {
         var application = SingletonProvider<TestSetup>.Instance.GetApp();
         for (var i = 0; i < 5; i++)
         {
            application.Stop();

            application.Start();
         }
      }

      [Test]
      public void TestInternals()
      {
         var application = SingletonProvider<TestSetup>.Instance.GetApp();

         application.Utilities.RunTestSuite("I know what I am doing.");
      }

      [Test]
      public void TestLanguages()
      {
         var application = SingletonProvider<TestSetup>.Instance.GetApp();

         var oLanguageSwedish = application.GlobalObjects.Languages.get_ItemByName("swedish");
         var oLanguageEnglish = application.GlobalObjects.Languages.get_ItemByName("english");

         var sSWE = oLanguageSwedish.get_String("File");
         var sENG = oLanguageEnglish.get_String("File");

         Assert.AreEqual(sENG, "File");
         Assert.AreNotEqual(sSWE, sENG);
         Assert.AreNotEqual(sSWE, "");
      }

      [Test]
      public void TestFrenchIsAvailable()
      {
         var application = SingletonProvider<TestSetup>.Instance.GetApp();

         var french = application.GlobalObjects.Languages.get_ItemByName("french");

         Assert.AreEqual("Fichier", french.get_String("File"));

         // The last strings of the file, which shows that all of it was read.
         Assert.AreEqual("Contr\u00F4le de s\u00E9curit\u00E9", french.get_String("Security check"));
      }
   }
}