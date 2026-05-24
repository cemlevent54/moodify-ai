using System;
using System.Collections.Generic;
using NLog;
using Npgsql;
using moodify_ai_app.Infrastructure;
using Newtonsoft.Json;

namespace moodify_ai_app.Repositories
{
    public class ChatSession
    {
        public Guid SessionId { get; set; }
        public Guid UserId { get; set; }
        public string Title { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ChatRepository
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        public List<ChatSession> GetUserSessions(Guid userId, int limit = 0)
        {
            var sessions = new List<ChatSession>();
            using (var conn = DbConnectionHelper.GetConnection())
            {
                conn.Open();
                string sql = "SELECT session_id, user_id, title, created_at FROM chat_sessions WHERE user_id = @userId ORDER BY created_at DESC";
                if (limit > 0) sql += " LIMIT @limit";
                using (var cmd = new NpgsqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("userId", userId);
                    if (limit > 0) cmd.Parameters.AddWithValue("limit", limit);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            sessions.Add(new ChatSession
                            {
                                SessionId = reader.GetGuid(0),
                                UserId = reader.GetGuid(1),
                                Title = reader.IsDBNull(2) ? "Sohbet" : reader.GetString(2),
                                CreatedAt = reader.GetDateTime(3)
                            });
                        }
                    }
                }
            }
            return sessions;
        }

        public Guid CreateSession(Guid userId, string title)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "INSERT INTO chat_sessions (user_id, title) VALUES (@userId, @title) RETURNING session_id";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@userId", userId);
                    command.Parameters.AddWithValue("@title", (object)title ?? DBNull.Value);
                    return (Guid)command.ExecuteScalar();
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error creating session"); throw; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public Guid SaveMessage(Guid sessionId, int senderType, string content, bool isActionable = false, object actionData = null)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"
                    INSERT INTO messages (session_id, sender_type, content, is_actionable, action_data) 
                    VALUES (@sid, @type, @content, @act, @data)
                    RETURNING message_id";
                
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@type", senderType);
                    command.Parameters.AddWithValue("@content", content);
                    command.Parameters.AddWithValue("@act", isActionable);
                    command.Parameters.AddWithValue("@data", actionData != null ? JsonConvert.SerializeObject(actionData) : (object)DBNull.Value);
                    if (actionData != null) command.Parameters["@data"].NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Jsonb;

                    return (Guid)command.ExecuteScalar();
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error saving message"); throw; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public List<dynamic> GetSessionMessagesFull(Guid sessionId, int limit = 50)
        {
            var messages = new List<dynamic>();
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"
                    SELECT m.sender_type, m.content, m.is_actionable, m.action_data, p.playlist_id as draft_id, p.proposed_name, p.raw_songs_data
                    FROM messages m
                    LEFT JOIN playlists p ON m.message_id = p.trigger_message_id
                    WHERE m.session_id = @sid 
                    ORDER BY m.sent_at ASC 
                    LIMIT @limit";
                
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@limit", limit);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            messages.Add(new {
                                Role = reader.GetInt32(0),
                                Content = reader.GetString(1),
                                IsActionable = reader.GetBoolean(2),
                                ActionData = reader.IsDBNull(3) ? null : JsonConvert.DeserializeObject<dynamic>(reader.GetString(3)),
                                DraftId = reader.IsDBNull(4) ? (Guid?)null : reader.GetGuid(4),
                                PlaylistName = reader.IsDBNull(5) ? null : reader.GetString(5),
                                Songs = reader.IsDBNull(6) ? null : JsonConvert.DeserializeObject<List<string>>(reader.GetString(6))
                            });
                        }
                    }
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error fetching full messages"); }
            finally { DbConnectionHelper.SafeClose(connection); }
            return messages;
        }

        public List<(int Role, string Content)> GetSessionMessages(Guid sessionId, int limit = 10)
        {
            var messages = new List<(int Role, string Content)>();
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "SELECT sender_type, content FROM messages WHERE session_id = @sid ORDER BY sent_at ASC LIMIT @limit";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@limit", limit);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read()) messages.Add((reader.GetInt32(0), reader.GetString(1)));
                    }
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error fetching messages"); }
            finally { DbConnectionHelper.SafeClose(connection); }
            return messages;
        }

        public Guid CreatePendingPlaylist(Guid sessionId, string name, List<string> songs, Guid triggerMessageId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"
                    INSERT INTO playlists (session_id, proposed_name, raw_songs_data, trigger_message_id, status) 
                    VALUES (@sid, @name, @songs, @tmid, 'Pending') 
                    RETURNING playlist_id";
                
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@name", name);
                    command.Parameters.AddWithValue("@songs", JsonConvert.SerializeObject(songs));
                    command.Parameters["@songs"].NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Jsonb;
                    command.Parameters.AddWithValue("@tmid", triggerMessageId);
                    
                    return (Guid)command.ExecuteScalar();
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error creating playlist draft"); throw; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public bool IsSessionOwnedByUser(Guid sessionId, Guid userId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "SELECT COUNT(1) FROM chat_sessions WHERE session_id = @sid AND user_id = @uid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@uid", userId);
                    long count = Convert.ToInt64(command.ExecuteScalar());
                    return count > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error checking session ownership");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public bool IsPlaylistOwnedByUser(Guid playlistId, Guid userId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"
                    SELECT COUNT(1) 
                    FROM playlists p 
                    JOIN chat_sessions s ON p.session_id = s.session_id 
                    WHERE p.playlist_id = @pid AND s.user_id = @uid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@pid", playlistId);
                    command.Parameters.AddWithValue("@uid", userId);
                    long count = Convert.ToInt64(command.ExecuteScalar());
                    return count > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error checking playlist ownership");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public (Guid PlaylistId, Guid SessionId, string ProposedName, List<string> Songs, string Status)? GetPlaylistById(Guid playlistId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "SELECT playlist_id, session_id, proposed_name, raw_songs_data, status FROM playlists WHERE playlist_id = @pid LIMIT 1";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@pid", playlistId);
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            string songsJson = reader.IsDBNull(3) ? "[]" : reader.GetString(3);
                            return (
                                PlaylistId: reader.GetGuid(0),
                                SessionId: reader.GetGuid(1),
                                ProposedName: reader.GetString(2),
                                Songs: JsonConvert.DeserializeObject<List<string>>(songsJson),
                                Status: reader.IsDBNull(4) ? "Pending" : reader.GetString(4)
                            );
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error fetching playlist by ID");
            }
            finally { DbConnectionHelper.SafeClose(connection); }
            return null;
        }

        public bool UpdatePlaylistStatus(Guid playlistId, string status)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "UPDATE playlists SET status = @status WHERE playlist_id = @pid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@pid", playlistId);
                    command.Parameters.AddWithValue("@status", status);
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error updating playlist status");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public bool UpdateSessionTitle(Guid sessionId, string title)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "UPDATE chat_sessions SET title = @title WHERE session_id = @sid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@title", title);
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error updating session title");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }
    }
}

