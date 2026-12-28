using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using moodify_ai_app.Infrastructure;

namespace moodify_ai_app.Demo
{
    /// <summary>
    /// Stands in for the AI provider in demo mode. Replies come from demo/ai-scenarios.json and
    /// are streamed in Gemini's SSE format, so the rest of the chat flow is the real one.
    /// Makes no network calls.
    /// </summary>
    internal static class DemoAiProvider
    {
        // Starts of words that mean "do it" (kaydet, ekle, oluştur), as in the real system prompt.
        private static readonly string[] SaveWords = { "kaydet", "ekle", "olustur" };

        private static readonly Lazy<ScenarioFile> Script = new Lazy<ScenarioFile>(() =>
            JsonConvert.DeserializeObject<ScenarioFile>(File.ReadAllText(DemoMode.DataFile("ai-scenarios.json"), Encoding.UTF8)));

        // Last variant shown per user and scenario, so that "Yeniden Dene" moves on to other songs.
        private static readonly ConcurrentDictionary<string, int> LastVariant = new ConcurrentDictionary<string, int>();

        public static HttpResponseMessage StreamReply(List<(string Role, string Content)> history, string userName, bool regenerate)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new SseStream(SplitIntoChunks(Reply(history, userName, regenerate))))
            };
            response.Content.Headers.TryAddWithoutValidation("Content-Type", "text/event-stream; charset=utf-8");
            return response;
        }

        public static string Reply(List<(string Role, string Content)> history, string userName, bool regenerate = false)
        {
            string message = LastMessage(history, "user");
            var scenario = FindScenario(message);
            var variants = scenario?.Variants;
            string id = scenario?.Id;
            string mood = scenario?.MoodTheme;

            if (HasList(history) && Matches(message, Script.Value.FollowUp.Keywords) > 0)
            {
                variants = Script.Value.FollowUp.Variants;
                id = "followUp";
                mood = mood ?? "energy";
            }

            string name = DisplayName(userName);
            if (variants == null) return AddName(Script.Value.Fallback.Text, name);

            int index = LastVariant.AddOrUpdate($"{userName}|{id}", 0,
                (_, last) => regenerate ? (last + 1) % variants.Count : 0);
            var variant = variants[index];

            var text = new StringBuilder(AddName(variant.Text, name)).Append("\n\n");
            foreach (var s in variant.Songs) text.Append($"* {s.Song}: {s.Reason}\n");

            string json = JsonConvert.SerializeObject(new
            {
                intent = "create_playlist",
                playlist_name = variant.PlaylistName,
                songs = variant.Songs.Select(s => s.Song),
                auto_save = Matches(message, SaveWords) > 0,
                mood_theme = mood
            }, Formatting.Indented);
            return text.Append("\n```json\n").Append(json).Append("\n```").ToString();
        }

        public static string Title(string userMessage) =>
            FindScenario(userMessage)?.Title ?? Script.Value.Fallback.Title;

        /// <summary>The scenario with the most keywords in the message; the first one wins a tie.</summary>
        private static Scenario FindScenario(string message) =>
            Script.Value.Scenarios
                .Select(s => new { Scenario = s, Score = Matches(message, s.Keywords) })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .FirstOrDefault()?.Scenario;

        /// <summary>Keywords match the start of a word, so "enerji" also finds "enerjik".</summary>
        private static int Matches(string message, IEnumerable<string> keywords)
        {
            string text = " " + DemoText.Normalize(message);
            return keywords.Count(k => text.Contains(" " + DemoText.Normalize(k)));
        }

        private static string LastMessage(List<(string Role, string Content)> history, string role) =>
            history.LastOrDefault(m => m.Role == role).Content ?? "";

        /// <summary>Saved messages no longer carry the JSON block, but their song lines are still there.</summary>
        private static bool HasList(List<(string Role, string Content)> history) =>
            history.Any(m => m.Role == "assistant" && Regex.IsMatch(m.Content ?? "", @"^\* .+ - .+", RegexOptions.Multiline));

        private static string DisplayName(string userName)
        {
            if (string.IsNullOrWhiteSpace(userName)) return "";
            var turkish = CultureInfo.GetCultureInfo("tr-TR");
            return userName.Substring(0, 1).ToUpper(turkish) + userName.Substring(1);
        }

        private static string AddName(string text, string name)
        {
            string result = text.Replace("{name}, ", name == "" ? "" : name + ", ")
                                .Replace(" {name}", name == "" ? "" : " " + name);
            return result.Substring(0, 1).ToUpper(CultureInfo.GetCultureInfo("tr-TR")) + result.Substring(1);
        }

        /// <summary>Groups of 2 to 4 words, each with the white space that follows it.</summary>
        private static List<string> SplitIntoChunks(string text)
        {
            var words = Regex.Matches(text, @"\s*\S+\s*").Cast<Match>().Select(m => m.Value).ToList();
            var random = new Random();
            var chunks = new List<string>();
            for (int i = 0; i < words.Count;)
            {
                int count = random.Next(2, 5);
                chunks.Add(string.Concat(words.Skip(i).Take(count)));
                i += count;
            }
            return chunks;
        }

        /// <summary>Hands out one Gemini-shaped SSE event per read, 30 to 60 ms apart.</summary>
        private sealed class SseStream : Stream
        {
            private readonly IEnumerator<string> _chunks;
            private readonly Random _random = new Random();
            private byte[] _event = new byte[0];
            private int _offset;

            public SseStream(IEnumerable<string> chunks)
            {
                _chunks = chunks.GetEnumerator();
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_offset == _event.Length)
                {
                    if (!NextEvent()) return 0;
                    Thread.Sleep(_random.Next(30, 61));
                }
                return CopyTo(buffer, offset, count);
            }

            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                if (_offset == _event.Length)
                {
                    if (!NextEvent()) return 0;
                    await Task.Delay(_random.Next(30, 61), cancellationToken).ConfigureAwait(false);
                }
                return CopyTo(buffer, offset, count);
            }

            private bool NextEvent()
            {
                if (!_chunks.MoveNext()) return false;
                string json = JsonConvert.SerializeObject(new
                {
                    candidates = new[] { new { content = new { role = "model", parts = new[] { new { text = _chunks.Current } } } } }
                });
                _event = Encoding.UTF8.GetBytes($"data: {json}\n\n");
                _offset = 0;
                return true;
            }

            private int CopyTo(byte[] buffer, int offset, int count)
            {
                int length = Math.Min(count, _event.Length - _offset);
                Buffer.BlockCopy(_event, _offset, buffer, offset, length);
                _offset += length;
                return length;
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }

        private sealed class ScenarioFile
        {
            [JsonProperty("scenarios")] public List<Scenario> Scenarios { get; set; }
            [JsonProperty("followUp")] public Scenario FollowUp { get; set; }
            [JsonProperty("fallback")] public Fallback Fallback { get; set; }
        }

        private sealed class Scenario
        {
            [JsonProperty("id")] public string Id { get; set; }
            [JsonProperty("keywords")] public List<string> Keywords { get; set; }
            [JsonProperty("title")] public string Title { get; set; }
            [JsonProperty("mood_theme")] public string MoodTheme { get; set; }
            [JsonProperty("variants")] public List<Variant> Variants { get; set; }
        }

        private sealed class Variant
        {
            [JsonProperty("text")] public string Text { get; set; }
            [JsonProperty("playlist_name")] public string PlaylistName { get; set; }
            [JsonProperty("songs")] public List<SongLine> Songs { get; set; }
        }

        private sealed class SongLine
        {
            [JsonProperty("song")] public string Song { get; set; }
            [JsonProperty("reason")] public string Reason { get; set; }
        }

        private sealed class Fallback
        {
            [JsonProperty("title")] public string Title { get; set; }
            [JsonProperty("text")] public string Text { get; set; }
        }
    }
}
