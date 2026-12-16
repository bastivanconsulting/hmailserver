// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using hMailServer.Administrator.Nodes;
using hMailServer.Shared;

namespace hMailServer.Administrator.Utilities
{
   /// <summary>
   ///    Draws the icons of the navigation tree using the icon font which is included in
   ///    Windows 10 and Windows Server 2016 and later.
   /// </summary>
   internal static class TreeIcons
   {
      private const string FontName = "Segoe MDL2 Assets";
      private const int Size = 20;

      // Used for the symbols which older versions of the font lack.
      private const char FallbackCharacter = '\uE8A5';
      private const ushort MissingGlyph = 0xFFFF;

      private static readonly Color ItemColor = Color.FromArgb(86, 104, 150);
      private static readonly Color BlockColor = Color.FromArgb(214, 52, 71);

      private static readonly Dictionary<Type, Glyph> Glyphs = new Dictionary<Type, Glyph>
      {
         {typeof(NodeWelcome), new Glyph('\uE80F', Theme.Blue)},
         {typeof(NodeStatus), new Glyph('\uE946', Theme.Blue)},

         {typeof(NodeDomains), new Glyph('\uE774', Theme.Blue)},
         {typeof(NodeDomain), new Glyph('\uE909', ItemColor)},
         {typeof(NodeAccounts), new Glyph('\uE716', Theme.Blue)},
         {typeof(NodeAccount), new Glyph('\uE77B', ItemColor)},
         {typeof(NodeAliases), new Glyph('\uE8AB', Theme.Blue)},
         {typeof(NodeAlias), new Glyph('\uE8AB', ItemColor)},
         {typeof(NodeDistributionLists), new Glyph('\uE8F3', Theme.Blue)},
         {typeof(NodeDistributionList), new Glyph('\uE8F3', ItemColor)},

         {typeof(NodeGlobalRules), new Glyph('\uE71C', Theme.Blue)},

         {typeof(NodeProtocols), new Glyph('\uE968', Theme.Blue)},
         {typeof(NodeProtocolSMTP), new Glyph('\uE724', Theme.Blue)},
         {typeof(NodeProtocolPOP3), new Glyph('\uE896', Theme.Blue)},
         {typeof(NodeProtocolIMAP), new Glyph('\uE715', Theme.Blue)},
         {typeof(NodeRoutes), new Glyph('\uE8F0', Theme.Blue)},
         {typeof(NodeRoute), new Glyph('\uE8F0', ItemColor)},
         {typeof(NodeOutboundRelays), new Glyph('\uE898', Theme.Blue)},
         {typeof(NodeOutboundRelay), new Glyph('\uE898', ItemColor)},
         {typeof(NodeGroups), new Glyph('\uE902', Theme.Blue)},
         {typeof(NodeGroup), new Glyph('\uE902', ItemColor)},

         {typeof(NodeSecurityCheck), new Glyph('\uE9D5', Theme.Blue)},
         {typeof(NodeServerCheck), new Glyph('\uE774', Theme.Blue)},
         {typeof(NodeAntiSpam), new Glyph('\uE71C', Theme.Blue)},
         {typeof(NodeDNSBlackLists), new Glyph('\uE8F8', BlockColor)},
         {typeof(NodeDNSBlackList), new Glyph('\uE8F8', ItemColor)},
         {typeof(NodeSURBLServers), new Glyph('\uE71B', BlockColor)},
         {typeof(NodeSURBLServer), new Glyph('\uE71B', ItemColor)},
         {typeof(NodeGreyListing), new Glyph('\uE823', Theme.Blue)},
         {typeof(NodeWhiteListing), new Glyph('\uE8FB', Theme.Blue)},
         {typeof(NodeAntiVirus), new Glyph('\uEBE8', Theme.Blue)},
         {typeof(NodeLogging), new Glyph('\uE8A5', Theme.Blue)},

         {typeof(NodeAdvanced), new Glyph('\uE9E9', Theme.Blue)},
         {typeof(NodeAutoBan), new Glyph('\uECE4', BlockColor)},
         {typeof(NodeSSLCertificates), new Glyph('\uEB95', Theme.Blue)},
         {typeof(NodeSSLCertificate), new Glyph('\uEB95', ItemColor)},
         {typeof(NodeIPRanges), new Glyph('\uEC05', Theme.Blue)},
         {typeof(NodeIPRange), new Glyph('\uEC05', ItemColor)},
         {typeof(NodeIncomingRelays), new Glyph('\uE8B5', Theme.Blue)},
         {typeof(NodeIncomingRelay), new Glyph('\uE8B5', ItemColor)},
         {typeof(NodeMirror), new Glyph('\uE8C8', Theme.Blue)},
         {typeof(NodePasswordHashing), new Glyph('\uE8D7', Theme.Blue)},
         {typeof(NodePerformance), new Glyph('\uEC4A', Theme.Blue)},
         {typeof(NodeServerMessages), new Glyph('\uE8BD', Theme.Blue)},
         {typeof(NodeServerMessage), new Glyph('\uE8BD', ItemColor)},
         {typeof(NodeSslTls), new Glyph('\uE72E', Theme.Blue)},
         {typeof(NodeScripts), new Glyph('\uE943', Theme.Blue)},
         {typeof(NodeTCPIPPorts), new Glyph('\uE839', Theme.Blue)},
         {typeof(NodeTCPIPPort), new Glyph('\uE839', ItemColor)},

         {typeof(NodeBackup), new Glyph('\uE74E', Theme.Blue)},
         {typeof(NodeCluster), new Glyph('\uE968', Theme.Blue)},
         {typeof(NodeMXQuery), new Glyph('\uE721', Theme.Blue)},
         {typeof(NodeServerSendout), new Glyph('\uE789', Theme.Blue)},
         {typeof(NodeDiagnostics), new Glyph('\uE95E', Theme.Blue)},
      };

      /// <summary>
      ///    Replaces the images in the list. They are kept if the font is missing.
      /// </summary>
      public static void Load(ImageList list)
      {
         if (!IsFontInstalled)
            return;

         list.Images.Clear();
         list.ColorDepth = ColorDepth.Depth32Bit;
         list.ImageSize = new Size(Size, Size);

         foreach (var entry in Glyphs)
         {
            using (var image = Draw(entry.Value.Character, entry.Value.Color, Size))
               list.Images.Add(entry.Key.Name, image);
         }
      }

      /// <summary>
      ///    The name of the image of a node, or null if it has none of its own.
      /// </summary>
      public static string GetKey(ImageList list, INode node)
      {
         string key = node.GetType().Name;

         return list.Images.ContainsKey(key) ? key : null;
      }

      private static bool IsFontInstalled
      {
         get
         {
            // Another font is returned if the requested one is not installed.
            using (var font = new Font(FontName, 16F))
               return font.Name == FontName;
         }
      }

      /// <summary>
      ///    Draws a symbol from the icon font, or returns null if the font is missing.
      /// </summary>
      public static Bitmap Draw(char symbol, Color color, int size)
      {
         if (!IsFontInstalled)
            return null;

         var image = new Bitmap(size, size);

         using (var font = new Font(FontName, size * 0.8F, FontStyle.Regular, GraphicsUnit.Pixel))
         using (var graphics = Graphics.FromImage(image))
         using (var brush = new SolidBrush(color))
         using (var format = new StringFormat(StringFormat.GenericTypographic))
         {
            format.Alignment = StringAlignment.Center;
            format.LineAlignment = StringAlignment.Center;

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            char character = Exists(graphics, font, symbol) ? symbol : FallbackCharacter;
            graphics.DrawString(character.ToString(), font, brush, new RectangleF(0, 0, size, size), format);
         }

         return image;
      }

      private static bool Exists(Graphics graphics, Font font, char character)
      {
         IntPtr fontHandle = font.ToHfont();
         IntPtr deviceContext = graphics.GetHdc();

         try
         {
            IntPtr previous = SelectObject(deviceContext, fontHandle);

            var indices = new ushort[1];
            const uint markMissing = 1;
            GetGlyphIndices(deviceContext, character.ToString(), 1, indices, markMissing);

            SelectObject(deviceContext, previous);

            return indices[0] != MissingGlyph;
         }
         finally
         {
            graphics.ReleaseHdc(deviceContext);
            DeleteObject(fontHandle);
         }
      }

      [DllImport("gdi32.dll", EntryPoint = "GetGlyphIndicesW", CharSet = CharSet.Unicode)]
      private static extern uint GetGlyphIndices(IntPtr deviceContext, string text, int count, [Out] ushort[] indices, uint flags);

      [DllImport("gdi32.dll")]
      private static extern IntPtr SelectObject(IntPtr deviceContext, IntPtr handle);

      [DllImport("gdi32.dll")]
      private static extern bool DeleteObject(IntPtr handle);

      private class Glyph
      {
         public readonly char Character;
         public readonly Color Color;

         public Glyph(char character, Color color)
         {
            Character = character;
            Color = color;
         }
      }
   }
}
