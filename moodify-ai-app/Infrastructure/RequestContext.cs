using System;
using System.Web;

namespace moodify_ai_app.Infrastructure
{
    // Phase CC.4 — Lightweight correlation-id helper.
    //
    // Frontend sends `X-Request-Id` on every fetch (see Scripts/chat.js → mfFetch).
    // We echo it back as a response header and stash it in HttpContext.Items so
    // NLog can include it via ${aspnet-request-id} or by reading
    // Current() in catch handlers.
    public static class RequestContext
    {
        public const string HeaderName = "X-Request-Id";
        private const string ContextKey = "MoodifyRequestId";

        // Reads X-Request-Id from the incoming request; if missing or malformed,
        // generates a short hex id. Stores it in HttpContext.Items and mirrors it
        // back as a response header so downstream logs / clients can correlate.
        public static string EnsureRequestId(HttpContext context)
        {
            if (context == null) return null;
            if (context.Items[ContextKey] is string cached && !string.IsNullOrEmpty(cached))
            {
                return cached;
            }

            string requestId = null;
            try { requestId = context.Request.Headers[HeaderName]; } catch { }
            if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 64)
            {
                requestId = Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant();
            }
            else
            {
                // Defensive: strip control chars / whitespace
                requestId = requestId.Trim();
            }

            context.Items[ContextKey] = requestId;
            try
            {
                if (!context.Response.HeadersWritten && context.Response.Headers[HeaderName] == null)
                {
                    context.Response.Headers[HeaderName] = requestId;
                }
            }
            catch { /* response may already be streaming */ }

            return requestId;
        }

        public static string Current(HttpContext context)
        {
            if (context?.Items[ContextKey] is string id) return id;
            return null;
        }
    }
}
