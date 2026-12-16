// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace hMailServer.Administrator.Utilities
{
   /// <summary>
   ///    The addresses which other organizations expect every domain to have (RFC 2142). They
   ///    are delivered to one mailbox, which can be read in this program and forwarded.
   /// </summary>
   internal static class ServiceAddresses
   {
      public const string Mailbox = "postmaster";

      private static readonly string[] Aliases = {"abuse", "hostmaster", "security", "webmaster"};

      /// <summary>
      ///    Creates those which are missing. Addresses which are already in use are not changed.
      /// </summary>
      public static void Create(hMailServer.Domain domain)
      {
         string mailbox = Mailbox + "@" + domain.Name;

         if (!Exists(domain, mailbox))
         {
            hMailServer.Accounts accounts = domain.Accounts;
            hMailServer.Account account = accounts.Add();

            account.Address = mailbox;
            account.Active = true;
            // Nobody knows the password. It's set on the page of the account, if the mailbox
            // should be opened in a mail client.
            account.Password = CreatePassword();
            account.Save();

            Marshal.ReleaseComObject(account);
            Marshal.ReleaseComObject(accounts);
         }

         foreach (string name in Aliases)
         {
            string address = name + "@" + domain.Name;

            if (Exists(domain, address))
               continue;

            hMailServer.Aliases aliases = domain.Aliases;
            hMailServer.Alias alias = aliases.Add();

            alias.Name = address;
            alias.Value = mailbox;
            alias.Active = true;
            alias.Save();

            Marshal.ReleaseComObject(alias);
            Marshal.ReleaseComObject(aliases);
         }
      }

      public static List<string> GetMissing(hMailServer.Domain domain)
      {
         var missing = new List<string>();

         foreach (string name in new List<string>(Aliases) {Mailbox})
         {
            string address = name + "@" + domain.Name;

            if (!Exists(domain, address))
               missing.Add(address);
         }

         return missing;
      }

      /// <summary>
      ///    Returns null if there is no such mailbox.
      /// </summary>
      public static hMailServer.Account GetMailbox(hMailServer.Domain domain)
      {
         hMailServer.Accounts accounts = domain.Accounts;

         try
         {
            return accounts.get_ItemByAddress(Mailbox + "@" + domain.Name);
         }
         catch (COMException)
         {
            return null;
         }
         finally
         {
            Marshal.ReleaseComObject(accounts);
         }
      }

      private static bool Exists(hMailServer.Domain domain, string address)
      {
         return Find(delegate { return domain.Accounts.get_ItemByAddress(address); }) ||
                Find(delegate { return domain.Aliases.get_ItemByName(address); }) ||
                Find(delegate { return domain.DistributionLists.get_ItemByAddress(address); });
      }

      private static bool Find(Func<object> lookup)
      {
         try
         {
            object item = lookup();

            if (item == null)
               return false;

            Marshal.ReleaseComObject(item);
            return true;
         }
         catch (COMException)
         {
            // This is how the server reports that there is no such item.
            return false;
         }
      }

      private static string CreatePassword()
      {
         var data = new byte[24];

         using (var generator = RandomNumberGenerator.Create())
            generator.GetBytes(data);

         return Convert.ToBase64String(data);
      }
   }
}
