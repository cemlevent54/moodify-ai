-- Demo data. Safe to run again: it puts the demo user back to this exact state
-- and leaves every other user alone.
-- Login: demo@example.com / demo12345
\encoding UTF8
BEGIN;

INSERT INTO users (user_id, username, email, password_hash, full_name,
                   spotify_user_id, spotify_refresh_token, spotify_display_name, spotify_avatar_url, spotify_scopes)
VALUES ('de300000-0000-4000-8000-000000000001', 'deniz', 'demo@example.com',
        -- BCrypt hash of the public demo password above
        '$2a$11$VbuNHsfRUSHgPyeMTQsTO.Kz8h6WZbKdMZV/22GI2uoBYwyJqisLe', 'Deniz',
        'demo-deniz', 'demo-only-not-secret', 'Deniz', NULL,
        'playlist-modify-public playlist-modify-private playlist-read-private user-read-private user-read-email streaming user-modify-playback-state user-read-playback-state ugc-image-upload')
ON CONFLICT (user_id) DO UPDATE SET
    username = EXCLUDED.username,
    email = EXCLUDED.email,
    password_hash = EXCLUDED.password_hash,
    full_name = EXCLUDED.full_name,
    spotify_user_id = EXCLUDED.spotify_user_id,
    spotify_refresh_token = EXCLUDED.spotify_refresh_token,
    spotify_display_name = EXCLUDED.spotify_display_name,
    spotify_avatar_url = EXCLUDED.spotify_avatar_url,
    spotify_scopes = EXCLUDED.spotify_scopes,
    app_refresh_token = NULL,
    refresh_token_expiry = NULL;

-- Messages and playlists go with their session (ON DELETE CASCADE).
DELETE FROM chat_sessions WHERE user_id = 'de300000-0000-4000-8000-000000000001';
DELETE FROM rate_limits WHERE key LIKE '%de300000-0000-4000-8000-000000000001%';

CREATE TEMP TABLE demo_chats (n INT, days_ago INT, title TEXT, question TEXT, answer TEXT) ON COMMIT DROP;
INSERT INTO demo_chats VALUES
(1, 1,  'Yağmurlu pazar sabahı',        'Yağmurlu bir pazar sabahı için ne dinlesem?',
        'Kahvenin yanına yumuşak bir akustik iyi gider, Deniz. Norah Jones ile başlayıp Nick Drake ile devam edebilirsin.'),
(2, 3,  'Koşu için yüksek tempo',       '5 km koşacağım, tempoyu düşürmeyen bir şeyler öner.',
        'Isınmaya Daft Punk, son kilometreye The Killers iyi gelir. Tempo hiç düşmesin!'),
(3, 6,  'Gece sürüşü, sakin elektronik', 'Gece yolda dinlemelik sakin elektronik arıyorum.',
        'Kavinsky ve Röyksopp boş yola çok yakışır, Deniz. Ses kısık, şehir ışıkları açık.'),
(4, 10, 'Sınav haftası odak',           'Sınav haftasındayım, dikkatimi dağıtmayacak müzik lazım.',
        'Sözsüz parçalar en iyisi. Nils Frahm ve Ólafur Arnalds arka planda sessizce eşlik eder.'),
(5, 15, 'Eski Türkçe pop',              'Eski Türkçe poptan nostaljik bir şeyler?',
        'Barış Manço, Ajda Pekkan ve MFÖ ile kısa bir zaman yolculuğuna çıkabiliriz.'),
(6, 21, 'Ev işi yaparken',              'Ev toplarken ne açayım?',
        'Hareketli ama yormayan bir şeyler: Queen ve ABBA ile işler çabuk biter.');

INSERT INTO chat_sessions (session_id, user_id, title, created_at)
SELECT ('de300000-0000-4000-8000-0000000001' || lpad(n::text, 2, '0'))::uuid,
       'de300000-0000-4000-8000-000000000001', title,
       LOCALTIMESTAMP - make_interval(days => days_ago)
FROM demo_chats;

INSERT INTO messages (message_id, session_id, sender_type, content, sent_at)
SELECT ('de300000-0000-4000-8000-0000000002' || n || sender)::uuid,
       ('de300000-0000-4000-8000-0000000001' || lpad(n::text, 2, '0'))::uuid,
       sender,
       CASE sender WHEN 1 THEN question ELSE answer END,
       LOCALTIMESTAMP - make_interval(days => days_ago, secs => -10 * sender)
FROM demo_chats CROSS JOIN generate_series(1, 2) AS sender;

COMMIT;
