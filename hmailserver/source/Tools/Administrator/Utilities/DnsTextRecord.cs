// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace hMailServer.Administrator.Utilities
{
   /// <summary>
   ///    Looks up TXT records, which the .NET Framework has no support for.
   /// </summary>
   internal static class DnsTextRecord
   {
      private const ushort TypeText = 16;
      private const uint BypassCache = 8;
      private const int FreeRecordList = 1;

      private const int RecordNotFound = 9501;
      private const int NameDoesNotExist = 9003;

      /// <summary>
      ///    Returns the texts published for the name, or an empty list if there are none.
      /// </summary>
      public static List<string> Query(string name)
      {
         var texts = new List<string>();
         IntPtr records;

         int result = DnsQuery(name, TypeText, BypassCache, IntPtr.Zero, out records, IntPtr.Zero);

         if (result == RecordNotFound || result == NameDoesNotExist)
            return texts;

         if (result != 0)
            throw new Win32Exception(result);

         try
         {
            int headerSize = Marshal.SizeOf(typeof(RecordHeader));

            for (IntPtr current = records; current != IntPtr.Zero;)
            {
               var header = (RecordHeader) Marshal.PtrToStructure(current, typeof(RecordHeader));

               if (header.Type == TypeText)
               {
                  // A count, followed by an aligned array of strings. Long texts are divided
                  // into several strings.
                  int count = Marshal.ReadInt32(current, headerSize);
                  var text = new StringBuilder();

                  for (int i = 0; i < count; i++)
                     text.Append(Marshal.PtrToStringUni(Marshal.ReadIntPtr(current, headerSize + IntPtr.Size * (i + 1))));

                  texts.Add(text.ToString());
               }

               current = header.Next;
            }
         }
         finally
         {
            DnsRecordListFree(records, FreeRecordList);
         }

         return texts;
      }

      [StructLayout(LayoutKind.Sequential)]
      private struct RecordHeader
      {
         public IntPtr Next;
         public IntPtr Name;
         public ushort Type;
         public ushort DataLength;
         public uint Flags;
         public uint TimeToLive;
         public uint Reserved;
      }

      [DllImport("dnsapi.dll", EntryPoint = "DnsQuery_W", CharSet = CharSet.Unicode)]
      private static extern int DnsQuery(string name, ushort type, uint options, IntPtr extra, out IntPtr results, IntPtr reserved);

      [DllImport("dnsapi.dll")]
      private static extern void DnsRecordListFree(IntPtr records, int freeType);
   }
}
