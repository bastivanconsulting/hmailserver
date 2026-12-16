// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Ganss.Xss;

namespace hMailServer.Web.Mail;

/// <summary>
/// Makes messages safe to show. The result is shown in a frame without scripts and with a content
/// security policy of its own, so that a mistake here is not enough to harm the user.
/// </summary>
public static partial class MessageHtml
{
    private static readonly HtmlSanitizer Incoming = Create(allowClasses: false);

    [GeneratedRegex(@"url\s*\(", RegexOptions.IgnoreCase)]
    private static partial Regex CssUrl();

    private static HtmlSanitizer Create(bool allowClasses)
    {
        var sanitizer = new HtmlSanitizer();

        foreach (string tag in (string[])["form", "input", "button", "select", "textarea", "option", "label", "fieldset", "legend", "optgroup", "datalist", "output", "keygen", "meter", "progress", "menu", "menuitem", "style"])
            sanitizer.AllowedTags.Remove(tag);

        sanitizer.AllowedSchemes.Clear();
        foreach (string scheme in (string[])["http", "https", "mailto", "tel", "cid", "data"])
            sanitizer.AllowedSchemes.Add(scheme);

        if (!allowClasses)
            sanitizer.AllowedAttributes.Remove("class");
        sanitizer.AllowedAttributes.Remove("id");
        sanitizer.AllowedAttributes.Remove("name");

        // A message must not be able to cover anything outside of its own text.
        sanitizer.AllowedCssProperties.Remove("position");

        // Only pictures may be included as data.
        sanitizer.FilterUrl += (_, args) =>
        {
            if (args.SanitizedUrl?.StartsWith("data:", StringComparison.OrdinalIgnoreCase) == true &&
                (args.Tag.TagName != "IMG" || !args.SanitizedUrl.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)))
                args.SanitizedUrl = null;
        };

        return sanitizer;
    }

    public static bool HasRemoteImages(string html)
    {
        using AngleSharp.Html.Dom.IHtmlDocument document = new HtmlParser().ParseDocument(html);
        return document.QuerySelectorAll("img[src],[background],[style]").Any(element => IsRemote(element.GetAttribute("src")) || IsRemote(element.GetAttribute("background")) ||
            CssUrl().IsMatch(element.GetAttribute("style") ?? ""));
    }

    private static bool IsRemote(string? url) => url != null &&
        (url.StartsWith("http:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("//", StringComparison.Ordinal));

    /// <summary>Remote pictures tell the sender that, when and where the message was read.</summary>
    public static string CreateDocument(string html, bool showImages, Func<string, string> getContentUrl)
    {
        string clean;
        lock (Incoming)
            clean = Incoming.Sanitize(html);

        using AngleSharp.Html.Dom.IHtmlDocument document = new HtmlParser().ParseDocument(clean);

        foreach (IElement element in document.QuerySelectorAll("img"))
        {
            string source = element.GetAttribute("src") ?? "";

            if (source.StartsWith("cid:", StringComparison.OrdinalIgnoreCase))
                element.SetAttribute("src", getContentUrl(Uri.UnescapeDataString(source[4..])));
            else if (!showImages && IsRemote(source))
                element.RemoveAttribute("src");

            element.RemoveAttribute("srcset");
        }

        if (!showImages)
        {
            foreach (IElement element in document.QuerySelectorAll("[background]"))
                element.RemoveAttribute("background");
            foreach (IElement element in document.QuerySelectorAll("[style]"))
            {
                if (CssUrl().IsMatch(element.GetAttribute("style") ?? ""))
                    element.RemoveAttribute("style");
            }
        }

        foreach (IElement element in document.QuerySelectorAll("a[href]"))
        {
            element.SetAttribute("target", "_blank");
            element.SetAttribute("rel", "noopener noreferrer nofollow");
        }

        return Wrap(document.Body?.InnerHtml ?? "");
    }

    public static string CreateDocumentFromText(string text)
    {
        string encoded = WebUtility.HtmlEncode(text);
        encoded = Link().Replace(encoded, match => $"<a href=\"{match.Value}\" target=\"_blank\" rel=\"noopener noreferrer nofollow\">{match.Value}</a>");
        // Not with a style, since a quoted text must also look right in other programs.
        encoded = encoded.ReplaceLineEndings("<br>").Replace("\t", "&nbsp; &nbsp; ").Replace("  ", "&nbsp; ");
        return Wrap("<div>" + encoded + "</div>");
    }

    [GeneratedRegex(@"https?://[^\s<>""']+[^\s<>""'.,;:!?)\]]")]
    private static partial Regex Link();

    private static string Wrap(string body) =>
        "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><base target=\"_blank\"><style>" +
        "html,body{margin:0;background:#fff}body{padding:2px;font:15px/1.5 \"Segoe UI\",system-ui,sans-serif;color:#1b2033;overflow-wrap:anywhere}" +
        "img{max-width:100%;height:auto}table{max-width:100%}pre{white-space:pre-wrap}blockquote{margin:0 0 0 8px;padding-left:12px;border-left:3px solid #d5dbec}a{color:#0549f5}" +
        "</style></head><body>" + body + "</body></html>";

    /// <summary>Also for what the user sends, since it can contain text from a received message.</summary>
    public static string CleanOutgoing(string html)
    {
        lock (Incoming)
            return Incoming.Sanitize(html);
    }

    public static string ToText(string html)
    {
        using AngleSharp.Html.Dom.IHtmlDocument document = new HtmlParser().ParseDocument(html);
        var text = new StringBuilder();
        if (document.Body != null)
            Append(document.Body, text);

        return Newlines().Replace(text.ToString(), "\n\n").Trim();
    }

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex Newlines();

    private static void Append(INode node, StringBuilder text)
    {
        foreach (INode child in node.ChildNodes)
        {
            if (child is IText value)
                text.Append(value.Data.Replace(' ', ' '));
            else if (child is IElement element)
            {
                string name = element.LocalName;
                bool block = name is "p" or "div" or "tr" or "li" or "h1" or "h2" or "h3" or "h4" or "blockquote" or "pre" or "table" or "ul" or "ol";

                if (name == "br")
                    text.Append('\n');
                else if (name is not ("style" or "script" or "head"))
                {
                    if (block && text.Length > 0 && text[^1] != '\n')
                        text.Append('\n');
                    if (name == "li")
                        text.Append("- ");
                    Append(element, text);
                    if (block && text.Length > 0 && text[^1] != '\n')
                        text.Append('\n');
                }
            }
        }
    }
}
