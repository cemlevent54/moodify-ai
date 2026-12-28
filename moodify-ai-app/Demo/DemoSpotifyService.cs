using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using Newtonsoft.Json;
using moodify_ai_app.DTOs.Spotify;
using moodify_ai_app.Infrastructure;
using moodify_ai_app.Services;

namespace moodify_ai_app.Demo
{
    /// <summary>
    /// Stands in for Spotify in demo mode: songs come from demo/spotify-catalog.json and playlists
    /// are kept in App_Data/demo-spotify.json. Overrides every method that would reach Spotify.
    /// </summary>
    public class DemoSpotifyService : SpotifyService
    {
        private const string Scopes =
            "playlist-modify-public playlist-modify-private playlist-read-private playlist-read-collaborative " +
            "user-read-private user-read-email streaming user-modify-playback-state user-read-playback-state " +
            "ugc-image-upload user-library-modify user-library-read";

        private static readonly object StoreLock = new object();
        private static readonly Random Random = new Random();

        private static readonly Lazy<List<SpotifyTrack>> Catalog = new Lazy<List<SpotifyTrack>>(() =>
            JsonConvert.DeserializeAnonymousType(
                File.ReadAllText(DemoMode.DataFile("spotify-catalog.json"), Encoding.UTF8),
                new { tracks = new List<SpotifyTrack>() }).tracks);

        private static string StorePath => Path.Combine(HttpRuntime.AppDomainAppPath, "App_Data", "demo-spotify.json");

        /// <summary>Replaces the OAuth round trip: marks the user as connected and returns to Settings.</summary>
        public string Connect(Guid userId)
        {
            UpdateSpotifyTokens(userId, "demo-" + userId.ToString("N").Substring(0, 8), DemoMode.FakeToken, "Deniz", null, Scopes);
            return "/settings?status=spotify_connected";
        }

        /// <summary>JPEG bytes of a playlist cover, or null when there is none.</summary>
        public static byte[] GetCover(string playlistId)
        {
            string cover = Read(playlistId)?.CoverBase64;
            return string.IsNullOrEmpty(cover) ? null : Convert.FromBase64String(cover);
        }

        public override Task<SpotifyTokenResponse> ExchangeCodeForTokensAsync(string code) => Task.FromResult(Token());

        public override Task<SpotifyTokenResponse> RefreshAccessTokenAsync(string refreshToken) => Task.FromResult(Token());

        public override Task<SpotifyProfile> GetUserProfileAsync(string accessToken) =>
            Task.FromResult(new SpotifyProfile { Id = "demo-deniz", DisplayName = "Deniz", Images = new List<SpotifyImage>() });

        public override async Task<string> SearchTrackAsync(string accessToken, string query)
        {
            await PauseAsync();
            string wanted = DemoText.Normalize(query);
            return Catalog.Value.FirstOrDefault(t => DemoText.Normalize(t.Artist + " " + t.Name) == wanted)?.Uri;
        }

        public override async Task<List<SpotifyTrack>> SearchTracksMultiAsync(string accessToken, string query, int limit = 5)
        {
            await PauseAsync();
            var words = DemoText.Normalize(query).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return new List<SpotifyTrack>();
            return Catalog.Value
                .Where(t => words.All(DemoText.Normalize($"{t.Artist} {t.Name} {t.Album}").Contains))
                .Take(limit)
                .ToList();
        }

        public override async Task<string> CreateFullPlaylistAsync(string accessToken, string playlistName, List<string> uris)
        {
            await PauseAsync();
            string id = "demo" + Guid.NewGuid().ToString("N").Substring(0, 18);
            Change(store => store[id] = new DemoPlaylist { Name = playlistName, Uris = uris ?? new List<string>() });
            return id;
        }

        public override async Task<bool> AddTracksToPlaylistAsync(string accessToken, string playlistId, List<string> uris)
        {
            await PauseAsync();
            return ChangePlaylist(playlistId, p => p.Uris.AddRange(uris ?? new List<string>()));
        }

        public override Task<PlaylistTracksResult> GetPlaylistTracksAsync(string accessToken, string playlistId, int limit = 50)
        {
            var playlist = Read(playlistId);
            var result = new PlaylistTracksResult();
            if (playlist == null) return Task.FromResult(result);

            string cover = string.IsNullOrEmpty(playlist.CoverBase64)
                ? null
                : "/api/spotify/demo-cover?playlistId=" + Uri.EscapeDataString(playlistId);
            result.Tracks = playlist.Uris
                .Select(uri => Catalog.Value.FirstOrDefault(t => t.Uri == uri))
                .Where(t => t != null)
                .Take(limit)
                .Select(t => new SpotifyTrack
                {
                    Uri = t.Uri,
                    Name = t.Name,
                    Artist = t.Artist,
                    Album = t.Album,
                    DurationMs = t.DurationMs,
                    AlbumImageUrl = cover // the playlist's own generated cover, never album art
                })
                .ToList();
            return Task.FromResult(result);
        }

        public override async Task<bool> RemoveTracksFromPlaylistAsync(string accessToken, string playlistId, IList<string> trackUris)
        {
            await PauseAsync();
            return ChangePlaylist(playlistId, p => p.Uris.RemoveAll(trackUris.Contains));
        }

        /// <summary>The browser plays the demo itself (Scripts/demo-mode.js); there is nothing to start here.</summary>
        public override Task<bool> StartPlaybackAsync(string accessToken, string deviceId, string contextUri = null,
            int? offsetIndex = null, string offsetTrackUri = null, IList<string> trackUris = null) => Task.FromResult(true);

        public override Task<bool> UploadPlaylistCoverImageAsync(string accessToken, string playlistId, string base64Jpeg) =>
            Task.FromResult(ChangePlaylist(playlistId, p => p.CoverBase64 = base64Jpeg));

        private static SpotifyTokenResponse Token() => new SpotifyTokenResponse
        {
            AccessToken = DemoMode.FakeToken,
            RefreshToken = DemoMode.FakeToken,
            TokenType = "Bearer",
            ExpiresIn = 3600,
            Scope = Scopes
        };

        private static Task PauseAsync()
        {
            lock (Random) return Task.Delay(Random.Next(150, 301));
        }

        private static Dictionary<string, DemoPlaylist> LoadStore() =>
            File.Exists(StorePath)
                ? JsonConvert.DeserializeObject<Dictionary<string, DemoPlaylist>>(File.ReadAllText(StorePath, Encoding.UTF8))
                  ?? new Dictionary<string, DemoPlaylist>()
                : new Dictionary<string, DemoPlaylist>();

        private static DemoPlaylist Read(string playlistId)
        {
            lock (StoreLock)
                return playlistId != null && LoadStore().TryGetValue(playlistId, out var playlist) ? playlist : null;
        }

        private static void Change(Action<Dictionary<string, DemoPlaylist>> change)
        {
            lock (StoreLock)
            {
                var store = LoadStore();
                change(store);
                Directory.CreateDirectory(Path.GetDirectoryName(StorePath));
                File.WriteAllText(StorePath, JsonConvert.SerializeObject(store, Formatting.Indented), Encoding.UTF8);
            }
        }

        private static bool ChangePlaylist(string playlistId, Action<DemoPlaylist> change)
        {
            bool found = false;
            Change(store =>
            {
                found = store.TryGetValue(playlistId, out var playlist);
                if (found) change(playlist);
            });
            return found;
        }

        private sealed class DemoPlaylist
        {
            public string Name { get; set; }
            public List<string> Uris { get; set; } = new List<string>();
            public string CoverBase64 { get; set; }
        }
    }
}
