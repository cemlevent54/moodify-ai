/** Every duration (ms), size and text of the demo recording. */
export const DESKTOP = { width: 1280, height: 800 };
/** Frames are taken at 2x, so text stays sharp when the montage zooms in. */
export const CAPTURE_SCALE = 2;

export const MESSAGES = {
  focus: "Yoğun bir çalışma seansına giriyorum, vokalsiz ve akıcı bir odak listesi istiyorum.",
  followUp: "Biraz daha enerjik olsun, listeye 3 şarkı daha ekle.",
  hook: "Koşu için yüksek tempolu bir liste oluştur",
};

export const TIMING = { typeDelay: 60, move: 550, beforeClick: 320, scroll: 600, zoom: 400 };

export const CARDS = {
  hookSeconds: 3.2,
  contextSeconds: 2.5,
  outroSeconds: 5,
  hook: "Describe a mood. Get a playlist.",
  context: "A chat that turns feelings<br>into Spotify playlists.",
  product: "Moodify AI",
  stack: "ASP.NET · LLM · Spotify API",
  repo: "github.com/cemlevent54/moodify-ai",
  note: "Recorded in demo mode: scripted AI replies, simulated Spotify.",
};

export const OUTPUT = {
  fps: 30,
  crf: 23,
  gifFps: 12,
  gifWidth: 960,
  limits: { video: 10e6, gif: 4e6, total: 15e6 },
  seconds: { min: 60, max: 90 },
};
