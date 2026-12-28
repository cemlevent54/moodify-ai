using System;
using System.IO;
using System.Web;

namespace moodify_ai_app.Infrastructure
{
    /// <summary>
    /// The single switch for the demo mode (DEMO_MODE=true). When it is off, which is the
    /// default, no demo code runs.
    /// </summary>
    public static class DemoMode
    {
        /// <summary>Stored as the Spotify token in demo mode; it opens nothing.</summary>
        public const string FakeToken = "demo-only-not-secret";

        private const string FontsUrl =
            "https://fonts.googleapis.com/css2?family=Figtree:wght@400;500;600;700;800&family=Material+Symbols+Rounded:opsz,wght,FILL,GRAD@20..48,100..700,0..1,-50..200&display=swap";

        public static bool IsEnabled => IsSetTo("DEMO_MODE", "true");

        /// <summary>AI_PROVIDER=DEMO is only honoured together with DEMO_MODE=true.</summary>
        public static bool UseScriptedAi => IsEnabled && IsSetTo("AI_PROVIDER", "DEMO");

        /// <summary>Attribute for the html element; page scripts read the flag from here.</summary>
        public static IHtmlString HtmlAttribute => new HtmlString(IsEnabled ? " data-demo-mode=\"true\"" : "");

        /// <summary>Fonts for the page head. The demo uses local copies so that it works offline.</summary>
        public static IHtmlString HeadHtml => new HtmlString(IsEnabled
            ? "<link rel=\"stylesheet\" href=\"/Content/demo/demo.css\" />\n    <script src=\"/Scripts/demo-mode.js\"></script>"
            : $"<link rel=\"stylesheet\" href=\"{HttpUtility.HtmlAttributeEncode(FontsUrl)}\" />");

        /// <summary>Full path of a file in the repository's demo folder, next to the web project.</summary>
        public static string DataFile(string name) =>
            Path.GetFullPath(Path.Combine(HttpRuntime.AppDomainAppPath, "..", "demo", name));

        private static bool IsSetTo(string key, string value) =>
            string.Equals(Environment.GetEnvironmentVariable(key)?.Trim(), value, StringComparison.OrdinalIgnoreCase);
    }
}
