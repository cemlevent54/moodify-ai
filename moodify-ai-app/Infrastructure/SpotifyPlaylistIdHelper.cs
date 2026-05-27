using System;

namespace moodify_ai_app.Infrastructure
{
    /// <summary>
    /// Spotify playlist kimliğini URI/URL/raw id formatlarından çıkarır.
    /// </summary>
    public static class SpotifyPlaylistIdHelper
    {
        public static string Normalize(string idOrUriOrUrl)
        {
            if (string.IsNullOrWhiteSpace(idOrUriOrUrl))
                return null;

            var s = idOrUriOrUrl.Trim();

            const string uriPrefix = "spotify:playlist:";
            if (s.StartsWith(uriPrefix, StringComparison.OrdinalIgnoreCase))
                s = s.Substring(uriPrefix.Length);

            const string pathMarker = "/playlist/";
            var pathIdx = s.IndexOf(pathMarker, StringComparison.OrdinalIgnoreCase);
            if (pathIdx >= 0)
                s = s.Substring(pathIdx + pathMarker.Length);

            var q = s.IndexOf('?');
            if (q >= 0)
                s = s.Substring(0, q);

            var slash = s.IndexOf('/');
            if (slash >= 0)
                s = s.Substring(0, slash);

            return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        }
    }
}
