// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using hMailServer.Administrator.Controls;
using hMailServer.Administrator.Nodes;

namespace hMailServer.Administrator.Utilities
{
   internal enum SecurityLevel
   {
      Good,
      Warning,
      Critical
   }

   /// <summary>
   ///    The outcome of one check, and the page where the setting is changed.
   /// </summary>
   internal class SecurityResult
   {
      public SecurityLevel Level;
      public string Title;
      public string Advice;
      public string Details;
      public Action Open;
   }

   /// <summary>
   ///    Compares the settings of the server with what is recommended. Nothing is changed.
   /// </summary>
   internal static class SecurityCheck
   {
      public static List<SecurityResult> Run()
      {
         var results = new List<SecurityResult>();

         hMailServer.Application application = APICreator.Application;
         hMailServer.Settings settings = application.Settings;

         try
         {
            CheckIPRanges(settings, results);
            CheckPorts(settings, results);
            CheckCertificates(settings, results);

            Add(results, settings.AutoBanOnLogonFailure, SecurityLevel.Critical, "Password guessing",
               "Turn on auto-ban to block addresses which try many passwords.", null,
               Open(Section.Security, null, typeof(NodeAutoBan)));

            Add(results, settings.SMTPRateLimitEnabled, SecurityLevel.Warning, "Rate limiting",
               "Turn on rate limiting, so that a stolen account can't send large amounts of spam.", null,
               Open(Section.Mail, "tabPage6", typeof(NodeProtocols), typeof(NodeProtocolSMTP)));

            Add(results, settings.VerifyRemoteSslCertificate, SecurityLevel.Warning, "Certificates of other servers",
               "Verify the certificates of the servers you connect to.", null,
               Open(Section.Security, null, typeof(NodeSslTls)));

            Add(results, settings.PasswordHashAutoUpgradeEnabled, SecurityLevel.Warning, "Stored passwords",
               "Upgrade stored passwords to the current algorithm when users log on.", null,
               Open(Section.Security, null, typeof(NodePasswordHashing)));

            CheckAntiSpam(settings, results);
         }
         finally
         {
            Marshal.ReleaseComObject(settings);
         }

         CheckDKIM(application, results);

         // The most important ones first. The order is otherwise kept.
         var sorted = new List<SecurityResult>();
         foreach (SecurityLevel level in new[] {SecurityLevel.Critical, SecurityLevel.Warning, SecurityLevel.Good})
            sorted.AddRange(results.FindAll(result => result.Level == level));

         return sorted;
      }

      private static void CheckIPRanges(hMailServer.Settings settings, List<SecurityResult> results)
      {
         var openRelays = new List<string>();
         var unencryptedLogons = new List<string>();

         hMailServer.SecurityRanges ranges = settings.SecurityRanges;

         for (int i = 0; i < ranges.Count; i++)
         {
            hMailServer.SecurityRange range = ranges[i];

            // Traffic from the server itself does not cross the network.
            bool isLocal = range.LowerIP == range.UpperIP && (range.LowerIP.StartsWith("127.") || range.LowerIP == "::1");
            bool allowsConnections = range.AllowSMTPConnections || range.AllowPOP3Connections || range.AllowIMAPConnections;

            if (!isLocal && allowsConnections)
            {
               // The sender address decides whether a sender is local, and anyone can write one.
               // So deliveries from local to external addresses need a logon as well.
               if (range.AllowSMTPConnections &&
                   ((range.AllowDeliveryFromRemoteToRemote && !range.RequireSMTPAuthExternalToExternal) ||
                    (range.AllowDeliveryFromLocalToRemote && !range.RequireSMTPAuthLocalToExternal)))
                  openRelays.Add(range.Name);

               if (!range.RequireSSLTLSForAuth)
                  unencryptedLogons.Add(range.Name);
            }

            Marshal.ReleaseComObject(range);
         }

         Marshal.ReleaseComObject(ranges);

         Add(results, openRelays.Count == 0, SecurityLevel.Critical, "Protection against relaying",
            "Anyone can send mail to anyone through this server. Require authentication for all deliveries to external addresses.",
            openRelays, Open(Section.Security, null, typeof(NodeIPRanges)));

         Add(results, unencryptedLogons.Count == 0, SecurityLevel.Critical, "Encrypted logon",
            "Passwords can be sent without encryption. Require SSL/TLS for authentication.",
            unencryptedLogons, Open(Section.Security, null, typeof(NodeIPRanges)));
      }

      private static void CheckPorts(hMailServer.Settings settings, List<SecurityResult> results)
      {
         var unencryptedPorts = new List<string>();

         hMailServer.TCPIPPorts ports = settings.TCPIPPorts;

         for (int i = 0; i < ports.Count; i++)
         {
            hMailServer.TCPIPPort port = ports[i];

            if (port.ConnectionSecurity == eConnectionSecurity.eCSNone)
               unencryptedPorts.Add(port.PortNumber.ToString());

            Marshal.ReleaseComObject(port);
         }

         Marshal.ReleaseComObject(ports);

         Add(results, unencryptedPorts.Count == 0, SecurityLevel.Warning, "Encrypted connections",
            "Add a certificate and choose STARTTLS or SSL/TLS for every port.",
            unencryptedPorts, Open(Section.Mail, null, typeof(NodeTCPIPPorts)));
      }

      private static void CheckCertificates(hMailServer.Settings settings, List<SecurityResult> results)
      {
         const int warningDays = 14;

         var expiring = new List<string>();

         hMailServer.SSLCertificates certificates = settings.SSLCertificates;

         for (int i = 0; i < certificates.Count; i++)
         {
            hMailServer.SSLCertificate certificate = certificates[i];

            // Nothing is known about a file which can't be read, so it's listed as well.
            DateTime date;
            if (!DateTime.TryParse(certificate.ExpiryDate, out date) || date < DateTime.UtcNow.AddDays(warningDays))
               expiring.Add(certificate.Name);

            Marshal.ReleaseComObject(certificate);
         }

         Marshal.ReleaseComObject(certificates);

         Add(results, expiring.Count == 0, SecurityLevel.Critical, "Valid certificates",
            "Renew the certificates which have expired, or will expire within two weeks.",
            expiring, Open(Section.Security, null, typeof(NodeSSLCertificates)));
      }

      private static void CheckAntiSpam(hMailServer.Settings settings, List<SecurityResult> results)
      {
         hMailServer.AntiSpam antiSpam = settings.AntiSpam;

         var disabled = new List<string>();

         if (!antiSpam.UseSPF)
            disabled.Add("SPF");
         if (!antiSpam.DKIMVerificationEnabled)
            disabled.Add("DKIM");
         if (!antiSpam.DMARCEnabled)
            disabled.Add("DMARC");

         Marshal.ReleaseComObject(antiSpam);

         Add(results, disabled.Count == 0, SecurityLevel.Warning, "Forged senders",
            "Turn on SPF, DKIM and DMARC to recognize messages with a forged sender.",
            disabled, Open(Section.Security, null, typeof(NodeAntiSpam)));
      }

      private static void CheckDKIM(hMailServer.Application application, List<SecurityResult> results)
      {
         var unsigned = new List<string>();

         hMailServer.Domains domains = application.Domains;

         for (int i = 0; i < domains.Count; i++)
         {
            hMailServer.Domain domain = domains[i];

            if (domain.Active && !domain.DKIMSignEnabled)
               unsigned.Add(domain.Name);

            Marshal.ReleaseComObject(domain);
         }

         Marshal.ReleaseComObject(domains);

         Add(results, unsigned.Count == 0, SecurityLevel.Warning, "DKIM Signing",
            "Sign outgoing messages, so that other servers can verify that they come from you.",
            unsigned, Open(Section.Domains, null, typeof(NodeDomains)));
      }

      private static void Add(List<SecurityResult> results, bool good, SecurityLevel levelIfBad, string title, string advice,
         List<string> details, Action open)
      {
         results.Add(new SecurityResult
         {
            Level = good ? SecurityLevel.Good : levelIfBad,
            Title = title,
            Advice = advice,
            Details = details == null ? "" : string.Join(", ", details.ToArray()),
            Open = open
         });
      }

      private static Action Open(Section section, string tabPage, params Type[] pages)
      {
         var path = Array.ConvertAll<Type, ISearchNodeCriteria>(pages, page => new SearchNodeType(page));

         return delegate { Instances.MainForm.Navigate(section, tabPage, path); };
      }
   }
}
