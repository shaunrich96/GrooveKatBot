# GrooveKatBot

A Discord bot that joins voice channels and plays radios / YouTube music live streams / any audio URL just by pasting the link.

## Commands

Prefix commands (`!`):
* `!join` — join your voice channel
* `!play <url>` — play/enqueue a stream
* `!skip`, `!stop`, `!pause`, `!resume` — playback control
* `!queue` / `!np` — view queue and now-playing
* `!leave` — disconnect

Slash commands (`/`):
* `/play <url>` — play/enqueue a stream (YouTube, radio, Spotify, Apple Music, etc.)

Audio is streamed, never downloaded to disk, via **yt-dlp + FFmpeg**.

### Interactive now-playing panel

When you run `!play`, GrooveKatBot posts a control panel in that channel with:

* **Album art** (thumbnail) and track title
* **Progress bar** with current time / duration
* Buttons: ⏸️ Pause / ▶️ Resume, ⏭️ Skip, ⏹️ Stop, ⏪ −10s, ⏩ +10s, 🔍 Seek
* 🔍 Seek opens a modal where you type the exact seconds to jump to

The panel updates live as tracks change. Seek works by restarting FFmpeg at a `-ss` offset, so it's reliable on seekable media (files/recorded video) and best-effort on live streams.

Discord has no native "drag-to-seek" UI component for bots, so seeking is via the ±10s buttons and the seconds-input modal.

### YouTube live streams

YouTube live streams (24/7 radio streams, etc.) use HLS manifests that
**cannot be played directly through FFmpeg**. If you paste a YouTube live
stream URL, GrooveKatBot will tell you it's not supported. Use a regular
YouTube video URL instead, or an Icecast/Shoutcast radio stream URL.

### Screenshare / video live streams

discord.py exposes **no public screenshare or send-video API for bot voice clients** (there is no `FFmpegVideoSource` and no video methods on `VoiceClient`), so a bot account cannot start a screenshare live stream in a Discord voice channel.

Video URLs and live-stream URLs are still supported — GrooveKatBot extracts and plays their **audio** through FFmpeg. You'll hear the video/live stream, but there is no video/screen-share feed.

### Spotify & Apple Music

Spotify and Apple Music audio is DRM-protected and cannot be streamed directly. GrooveKatBot
instead resolves the URL to track metadata via the public APIs, then searches YouTube for the
matching audio and streams that.

* **Spotify** (tracks, playlists, albums, artists): requires `SPOTIFY_CLIENT_ID` and
  `SPOTIFY_CLIENT_SECRET` in `.env` (create an app at the [Spotify Developer Dashboard]).
* **Apple Music** (tracks, playlists, albums): uses the public iTunes Search API — no
  credentials needed.

Playlists are resolved and enqueued (capped at 50 tracks). "Live radio" stations from Spotify
or Apple Music are not directly streamable; only catalog tracks/playlists/albums resolve.

[Spotify Developer Dashboard]: https://developer.spotify.com/dashboard

## Setup

### 1. Create the bot on Discord
1. Go to the [Discord Developer Portal](https://discord.com/developers/applications) → **New Application** → name it "GrooveKatBot".
2. Go to **Bot** → copy the **Token** (reset it if needed) and save it.
3. Under **Privileged Gateway Intents**, enable **Message Content Intent**.
4. Go to **OAuth2 → URL Generator**:
   * Scopes: `bot` and `applications.commands` (needed for `/play` slash command)
   * Permissions: `Send Messages`, `Read Message History`, `Connect`, `Speak`, `Use Voice Activity`, `Embed Links`
   * Open the generated URL and add the bot to your server.

### 2. Install system dependencies

FFmpeg must be installed and on your `PATH` (the bot cannot start voice playback without it).

* macOS: `brew install ffmpeg opus`
* Debian/Ubuntu: `sudo apt install ffmpeg libopus-dev`
* Windows: download ffmpeg from ffmpeg.org and add `bin` to PATH

### 3. Install Python dependencies

```bash
cd GrooveKatBot
python3 -m venv venv
source venv/bin/activate
pip install -r requirements.txt
```

### 4. Configure

```bash
cp .env.example .env
# Edit .env and paste your Discord bot token into DISCORD_TOKEN
# (optional) add SPOTIFY_CLIENT_ID and SPOTIFY_CLIENT_SECRET to resolve Spotify URLs
# (optional) add GUILD_ID=your_server_id_here for instant slash-command sync
```

### 5. Run

```bash
source venv/bin/activate
python bot.py
```

Then in Discord: `!play https://youtu.be/...` or `!play http://icecast.radio.com:8000/stream`

## Notes

* YouTube live streams and YouTube Music URLs work out of the box via yt-dlp.
* Radio streams (`.mp3`, `.aac`, `.pls`, `.m3u`, Icecast/Shoutcast) are passed straight to FFmpeg.
* If voice audio is silent, make sure `libopus` is installed — discord.py needs it to encode voice.
