#!/usr/bin/env python3
"""
GrooveKatBot — Discord music & radio bot.

Commands (prefix: !, configurable via BOT_PREFIX in .env):
  !join        Join your voice channel
  !leave       Disconnect from voice
  !play <url>  Play/enqueue a YouTube video, YouTube Music live stream,
               Icecast/Shoutcast radio stream, Spotify track/playlist/album/artist,
               Apple Music track/playlist/album, or any URL yt-dlp/FFmpeg understand
  !skip        Skip the current track
  !stop        Stop playback and clear the queue
  !pause       Pause playback
  !resume      Resume playback
  !queue       Show the current queue
  !np          Show what's playing now

Audio is streamed (never downloaded to disk) via yt-dlp + FFmpeg.

Features
  * Interactive now-playing panel (album art, progress bar, pause/play, skip,
    stop, −10s/+10s seek, and a seconds-input seek modal) posted in the channel
    where !play was used and updated live as tracks change.
  * Seek is implemented by restarting FFmpeg at a `-ss` offset, so it works on
    seekable media (files/recorded video) but is best-effort on live streams.
  * Discord has no native "drag-to-seek" UI component, so seek is via the
    ±10s buttons and the seek modal.

Spotify / Apple Music notes:
  * Their audio is DRM-protected and cannot be streamed directly.
  * GrooveKatBot resolves the URL to track metadata via the public APIs, then
    searches YouTube for the matching audio and streams that.
  * Spotify requires SPOTIFY_CLIENT_ID + SPOTIFY_CLIENT_SECRET in .env.
  * Apple Music uses the public iTunes Search API (no credentials needed).

Screenshare / video:
  * discord.py exposes no public screenshare or send-video API for bot voice
    clients (no FFmpegVideoSource, no video methods on VoiceClient), so a bot
    account cannot start a screenshare live stream. Video / live-stream URLs are
    played as audio through FFmpeg.
"""

import asyncio
import json
import os
import re
import sys
import time
import urllib.parse
import urllib.request
from collections import deque
from dataclasses import dataclass

import discord
import yt_dlp
from discord.ext import commands
from dotenv import load_dotenv

load_dotenv()

TOKEN = os.getenv("DISCORD_TOKEN")
PREFIX = os.getenv("BOT_PREFIX", "!")
SPOTIFY_CLIENT_ID = os.getenv("SPOTIFY_CLIENT_ID")
SPOTIFY_CLIENT_SECRET = os.getenv("SPOTIFY_CLIENT_SECRET")
GUILD_ID = os.getenv("GUILD_ID")

FFMPEG_OPTIONS = {
    "before_options": "-reconnect 1 -reconnect_streamed 1 -reconnect_delay_max 5 -nostdin -fflags +genpts",
    "options": "-vn",
}

YTDL_OPTIONS = {
    "format": "bestaudio[acodec!=none]/best[acodec!=none]/best",
    "noplaylist": True,
    "quiet": True,
    "no_warnings": True,
    "default_search": "auto",
    "source_address": "0.0.0.0",
}

# --- Opus voice codec -------------------------------------------------------
if not discord.opus.is_loaded():
    _opus_candidates = ["libopus-0.dll", "libopus.so.0", "libopus.0.dylib", "libopus.dylib", "opus"]
    if sys.platform == "darwin":
        _opus_candidates += ["/opt/homebrew/lib/libopus.0.dylib", "/usr/local/lib/libopus.0.dylib"]
    for _opus_name in _opus_candidates:
        try:
            discord.opus.load_opus(_opus_name)
            break
        except OSError:
            continue

intents = discord.Intents.default()
intents.message_content = True
intents.voice_states = True
intents.guilds = True

bot = commands.Bot(command_prefix=commands.when_mentioned_or(PREFIX), intents=intents)

# --- Spotify (optional, via spotipy) ---------------------------------------
try:
    import spotipy
    from spotipy.oauth2 import SpotifyClientCredentials
    _SPOTIPY_AVAILABLE = True
except Exception:  # pragma: no cover - optional dependency
    _SPOTIPY_AVAILABLE = False


def _make_spotify_client():
    if not _SPOTIPY_AVAILABLE:
        return None
    if not SPOTIFY_CLIENT_ID or not SPOTIFY_CLIENT_SECRET \
            or SPOTIFY_CLIENT_ID == "your_spotify_client_id":
        return None
    try:
        return spotipy.Spotify(auth_manager=SpotifyClientCredentials(
            client_id=SPOTIFY_CLIENT_ID, client_secret=SPOTIFY_CLIENT_SECRET))
    except Exception:
        return None


_spotify = _make_spotify_client()

SPOTIFY_TRACK_RE = re.compile(r"open\.spotify\.com/track/([a-zA-Z0-9]{22})")
SPOTIFY_ALBUM_RE = re.compile(r"open\.spotify\.com/album/([a-zA-Z0-9]{22})")
SPOTIFY_PLAYLIST_RE = re.compile(r"open\.spotify\.com/playlist/([a-zA-Z0-9]{22})")
SPOTIFY_ARTIST_RE = re.compile(r"open\.spotify\.com/artist/([a-zA-Z0-9]{22})")


def spotify_queries(url: str) -> list[str]:
    """Resolve a Spotify URL to a list of 'Artist - Track' search queries."""
    if _spotify is None:
        return []

    m = SPOTIFY_TRACK_RE.search(url)
    if m:
        t = _spotify.track(m.group(1))
        return [f"{t['artists'][0]['name']} - {t['name']}"]

    m = SPOTIFY_ALBUM_RE.search(url)
    if m:
        res = _spotify.album_tracks(m.group(1))
        return [f"{a['artists'][0]['name']} - {a['name']}" for a in res.get("items", [])]

    m = SPOTIFY_PLAYLIST_RE.search(url)
    if m:
        queries = []
        res = _spotify.playlist_items(m.group(1),
                                      fields="items(track(name,artists(name))),next")
        while res:
            for item in res.get("items", []) or []:
                tr = item.get("track") or item
                if tr and tr.get("name") and tr.get("artists"):
                    queries.append(f"{tr['artists'][0]['name']} - {tr['name']}")
            if res.get("next"):
                res = _spotify.next(res)
            else:
                break
        return queries

    m = SPOTIFY_ARTIST_RE.search(url)
    if m:
        res = _spotify.artist_top_tracks(m.group(1))
        return [f"{t['artists'][0]['name']} - {t['name']}" for t in res.get("tracks", [])]

    return []


# --- Apple Music / iTunes (no credentials) ----------------------------------
APPLE_MUSIC_RE = re.compile(r"music\.apple\.com|itunes\.apple\.com")
APPLE_ID_RE = re.compile(r"/(\d{9,})(?:\?|$)")


def _itunes_get(params: dict) -> dict:
    qs = urllib.parse.urlencode(params)
    with urllib.request.urlopen(f"https://itunes.apple.com/search?{qs}", timeout=20) as r:
        return json.loads(r.read().decode("utf-8"))


def _itunes_track_queries(res: dict) -> list[str]:
    out = []
    for r in res.get("results", []):
        artist = r.get("artistName") or r.get("collectionName") or "Unknown Artist"
        name = r.get("trackName") or r.get("collectionName") or "Unknown Track"
        out.append(f"{artist} - {name}")
    return out


async def apple_music_queries(url: str) -> list[str]:
    """Resolve an Apple Music URL to a list of 'Artist - Track' search queries."""
    queries: list[str] = []

    m = APPLE_ID_RE.search(url)
    if m:
        try:
            res = await asyncio.get_event_loop().run_in_executor(
                None, lambda: _itunes_get({"id": m.group(1), "entity": "song", "limit": 50}))
            queries = _itunes_track_queries(res)
        except Exception:
            pass

    if not queries:
        pm = re.search(r"/(?:album|playlist|song|artist)/([^?/]+)/\d+", url)
        term = pm.group(1).replace("-", " ") if pm else None
        if term:
            try:
                res = await asyncio.get_event_loop().run_in_executor(
                    None, lambda: _itunes_get({"term": term, "entity": "song", "limit": 50}))
                queries = _itunes_track_queries(res)
            except Exception:
                pass

    return queries


# --- Track model ------------------------------------------------------------
@dataclass
class Track:
    title: str
    url: str
    stream_url: str
    requester: discord.Member | None
    thumbnail: str | None = None
    duration: int | None = None
    source: str | None = None


queues: dict[int, deque[Track]] = {}
current: dict[int, Track] = {}

# Per-guild playback state: track, start_time, offset, paused, paused_at
play_state: dict[int, dict] = {}
# Per-guild control panel: channel + message
panels: dict[int, dict] = {}
# Last context per guild (used by the after() callback to chain tracks)
last_channel: dict[int, discord.TextChannel] = {}

MAX_PLAYLIST_TRACKS = 50


def fmt_time(seconds: float | None) -> str:
    if not seconds:
        return "0:00"
    seconds = int(seconds)
    m, s = divmod(seconds, 60)
    h, m = divmod(m, 60)
    if h:
        return f"{h}:{m:02d}:{s:02d}"
    return f"{m}:{s:02d}"


def progress_bar(pos: float, dur: float, width: int = 14) -> str:
    if not dur or dur <= 0:
        return "?" * width
    ratio = min(max(pos / dur, 0.0), 1.0)
    filled = int(ratio * width)
    return "▬" * filled + "🔘" + "▬" * (width - filled - 1)


def get_position(guild_id: int) -> float:
    st = play_state.get(guild_id)
    if not st:
        return 0.0
    base = st.get("offset", 0.0)
    start = st.get("start_time", time.time())
    if st.get("paused"):
        return base + (st.get("paused_at", start) - start)
    return base + (time.time() - start)


async def extract_track(url: str, requester: discord.Member | None) -> Track:
    """Resolve a direct URL to a playable stream URL using yt-dlp."""

    def _extract() -> dict:
        with yt_dlp.YoutubeDL(YTDL_OPTIONS) as ydl:
            info = ydl.extract_info(url, download=False)
        if info.get("entries"):
            info = info["entries"][0]
        return info

    info = await asyncio.get_event_loop().run_in_executor(None, _extract)

    # YouTube live streams use HLS manifests that FFmpeg cannot play directly.
    # Give a clear error instead of silent failure.
    if info.get("is_live"):
        raise ValueError(
            "YouTube live streams use HLS manifests that can't be streamed "
            "directly through FFmpeg. Please use a regular YouTube video URL "
            "or an Icecast/Shoutcast radio stream URL instead."
        )

    return Track(
        title=info.get("title", "Unknown title"),
        url=info.get("webpage_url") or url,
        stream_url=info["url"],
        requester=requester,
        thumbnail=info.get("thumbnail"),
        duration=info.get("duration"),
        source="YouTube",
    )


async def track_from_query(query: str, requester: discord.Member | None) -> Track:
    """Search YouTube for a query and return the first match as a Track."""

    def _extract() -> dict:
        with yt_dlp.YoutubeDL(YTDL_OPTIONS) as ydl:
            info = ydl.extract_info(f"ytsearch:{query}", download=False)
        if info.get("entries"):
            info = info["entries"][0]
        return info

    info = await asyncio.get_event_loop().run_in_executor(None, _extract)
    vid = info.get("id", "")
    return Track(
        title=info.get("title", "Unknown title"),
        url=info.get("webpage_url") or f"https://www.youtube.com/watch?v={vid}",
        stream_url=info["url"],
        requester=requester,
        thumbnail=info.get("thumbnail"),
        duration=info.get("duration"),
        source="YouTube",
    )


async def resolve_source(url: str, requester: discord.Member | None) -> list[Track]:
    """Resolve any supported URL to a list of Tracks (YouTube-matched audio)."""
    if "open.spotify.com" in url:
        queries = spotify_queries(url)
        if not queries:
            raise ValueError(
                "No Spotify tracks found. Make sure SPOTIFY_CLIENT_ID and "
                "SPOTIFY_CLIENT_SECRET are set in .env."
            )
        tracks = []
        for q in queries[:MAX_PLAYLIST_TRACKS]:
            tracks.append(await track_from_query(q, requester))
        for t in tracks:
            t.source = "Spotify"
        return tracks

    if APPLE_MUSIC_RE.search(url):
        queries = await apple_music_queries(url)
        if not queries:
            raise ValueError("No Apple Music tracks found for that URL.")
        tracks = []
        for q in queries[:MAX_PLAYLIST_TRACKS]:
            tracks.append(await track_from_query(q, requester))
        for t in tracks:
            t.source = "Apple Music"
        return tracks

    # Default: direct URL via yt-dlp (YouTube, radio stream, video file, etc.)
    track = await extract_track(url, requester)
    low = url.lower()
    if "open.spotify.com" in low:
        track.source = "Spotify"
    elif "music.apple.com" in low or "itunes.apple.com" in low:
        track.source = "Apple Music"
    elif "youtube.com" in low or "youtu.be" in low:
        track.source = "YouTube"
    else:
        track.source = "Stream"
    return [track]


def get_vc(guild_id: int) -> discord.VoiceClient | None:
    for vc in bot.voice_clients:
        if vc.guild.id == guild_id:
            return vc
    return None


# --- Control panel ----------------------------------------------------------
class SeekModal(discord.ui.Modal, title="Seek to position"):
    seconds = discord.ui.TextInput(
        label="Seconds",
        placeholder="e.g. 45",
        min_length=1,
        max_length=10,
    )

    def __init__(self, guild_id: int):
        super().__init__()
        self.guild_id = guild_id

    async def on_submit(self, interaction: discord.Interaction) -> None:
        try:
            pos = float(self.seconds.value)
        except ValueError:
            return await interaction.response.send_message(
                "Please enter a valid number of seconds.", ephemeral=True)
        await interaction.response.defer()
        await seek_to(self.guild_id, pos)
        await refresh_panel(self.guild_id)


class NowPlayingView(discord.ui.View):
    def __init__(self, guild_id: int):
        super().__init__(timeout=None)
        self.guild_id = guild_id

    def _paused(self) -> bool:
        return bool(play_state.get(self.guild_id, {}).get("paused"))

    @discord.ui.button(label="⏸️ Pause", style=discord.ButtonStyle.secondary, row=0)
    async def pause_btn(self, interaction: discord.Interaction, button: discord.ui.Button):
        vc = get_vc(self.guild_id)
        if not vc or not vc.is_connected():
            return await interaction.response.send_message("Not connected to voice.", ephemeral=True)
        st = play_state.get(self.guild_id)
        if not st:
            return await interaction.response.send_message("Nothing is playing.", ephemeral=True)
        if self._paused():
            vc.resume()
            st["paused"] = False
            st["offset"] = get_position(self.guild_id)
            st["start_time"] = time.time()
            st["paused_at"] = None
            button.label = "⏸️ Pause"
        else:
            vc.pause()
            st["paused"] = True
            st["paused_at"] = time.time()
            button.label = "▶️ Resume"
        await interaction.response.defer()
        await refresh_panel(self.guild_id)

    @discord.ui.button(label="⏭️ Skip", style=discord.ButtonStyle.primary, row=0)
    async def skip_btn(self, interaction: discord.Interaction, button: discord.ui.Button):
        vc = get_vc(self.guild_id)
        if not vc or not vc.is_connected():
            return await interaction.response.send_message("Not connected to voice.", ephemeral=True)
        if not vc.is_playing() and not vc.is_paused():
            return await interaction.response.send_message("Nothing is playing.", ephemeral=True)
        await interaction.response.defer()
        vc.stop()  # triggers after() -> play_next

    @discord.ui.button(label="⏹️ Stop", style=discord.ButtonStyle.danger, row=0)
    async def stop_btn(self, interaction: discord.Interaction, button: discord.ui.Button):
        vc = get_vc(self.guild_id)
        if not vc or not vc.is_connected():
            return await interaction.response.send_message("Not connected to voice.", ephemeral=True)
        await interaction.response.defer()
        queues.get(self.guild_id, deque()).clear()
        current.pop(self.guild_id, None)
        play_state.pop(self.guild_id, None)
        vc.stop()
        await refresh_panel(self.guild_id, cleared=True)

    @discord.ui.button(label="⏪ −10s", style=discord.ButtonStyle.secondary, row=1)
    async def seek_back_btn(self, interaction: discord.Interaction, button: discord.ui.Button):
        await interaction.response.defer()
        await seek_by(self.guild_id, -10)
        await refresh_panel(self.guild_id)

    @discord.ui.button(label="⏩ +10s", style=discord.ButtonStyle.secondary, row=1)
    async def seek_fwd_btn(self, interaction: discord.Interaction, button: discord.ui.Button):
        await interaction.response.defer()
        await seek_by(self.guild_id, 10)
        await refresh_panel(self.guild_id)

    @discord.ui.button(label="🔍 Seek", style=discord.ButtonStyle.secondary, row=1)
    async def seek_btn(self, interaction: discord.Interaction, button: discord.ui.Button):
        await interaction.response.send_modal(SeekModal(self.guild_id))


async def seek_by(guild_id: int, delta: float) -> None:
    vc = get_vc(guild_id)
    st = play_state.get(guild_id)
    if not vc or not st:
        return
    pos = max(get_position(guild_id) + delta, 0.0)
    await seek_to(guild_id, pos, vc=vc)


async def seek_to(guild_id: int, pos: float, vc: discord.VoiceClient | None = None) -> None:
    if vc is None:
        vc = get_vc(guild_id)
    st = play_state.get(guild_id)
    if not vc or not st or not vc.is_connected():
        return
    track = st["track"]
    vc.stop()
    st["offset"] = pos
    st["start_time"] = time.time()
    st["paused"] = False
    st["paused_at"] = None
    before = f"-ss {pos} {FFMPEG_OPTIONS['before_options']}"
    source = discord.FFmpegPCMAudio(track.stream_url, before_options=before,
                                    options=FFMPEG_OPTIONS["options"])

    def after(error: Exception | None) -> None:
        if error:
            print(f"[GrooveKatBot] playback error: {error}")
        try:
            fut = asyncio.run_coroutine_threadsafe(play_next(guild_id, last_channel.get(guild_id), vc), bot.loop)
            fut.result(timeout=5)
        except Exception as exc:  # pragma: no cover - loop shutdown path
            print(f"[GrooveKatBot] failed to schedule next track: {exc}")

    vc.play(source, after=after)


async def refresh_panel(guild_id: int, cleared: bool = False) -> None:
    data = panels.get(guild_id)

    if cleared:
        if data and data.get("message"):
            try:
                await data["message"].edit(embed=discord.Embed(
                    title="Stopped", description="Playback stopped.",
                    color=discord.Color.red()), view=None)
            except discord.HTTPException:
                pass
        panels.pop(guild_id, None)
        play_state.pop(guild_id, None)
        return

    st = play_state.get(guild_id)
    if not st:
        if data and data.get("message"):
            try:
                await data["message"].delete()
            except discord.HTTPException:
                pass
            panels.pop(guild_id, None)
        return

    track = st["track"]
    embed = discord.Embed(
        title=track.title,
        url=track.url,
        description=f"Source: {track.source or 'Unknown'}",
        color=discord.Color.blurple(),
    )
    if track.thumbnail:
        embed.set_thumbnail(url=track.thumbnail)
    pos = get_position(guild_id)
    dur = track.duration or 0
    embed.add_field(
        name="Position",
        value=f"{progress_bar(pos, dur)}  {fmt_time(pos)} / {fmt_time(dur) if dur else '?'}",
        inline=False,
    )
    if track.requester:
        embed.set_footer(text=f"Requested by {track.requester.display_name}")
    view = NowPlayingView(guild_id)

    if data and data.get("message"):
        try:
            await data["message"].edit(embed=embed, view=view)
        except discord.HTTPException:
            pass
        return

    # Send a new panel in the channel where !play was invoked.
    target_channel = None
    if data and data.get("channel"):
        target_channel = data["channel"]
    elif guild_id in last_channel:
        target_channel = last_channel[guild_id]
    if not target_channel:
        return
    try:
        msg = await target_channel.send(embed=embed, view=view)
        panels[guild_id] = {"channel": target_channel, "message": msg}
    except discord.HTTPException:
        pass


async def play_next(guild_id: int, channel: discord.TextChannel | None, vc: discord.VoiceClient) -> None:
    last_channel[guild_id] = channel
    panels.setdefault(guild_id, {})["channel"] = channel

    q = queues.get(guild_id)
    if not q:
        current.pop(guild_id, None)
        play_state.pop(guild_id, None)
        await refresh_panel(guild_id, cleared=True)
        return

    track = q.popleft()
    current[guild_id] = track

    st = {"track": track, "start_time": time.time(), "paused": False,
          "offset": 0.0, "paused_at": None}
    play_state[guild_id] = st

    source = discord.FFmpegPCMAudio(track.stream_url, **FFMPEG_OPTIONS)

    def after(error: Exception | None) -> None:
        if error:
            print(f"[GrooveKatBot] playback error: {error}")
        try:
            fut = asyncio.run_coroutine_threadsafe(play_next(guild_id, channel, vc), bot.loop)
            fut.result(timeout=5)
        except Exception as exc:  # pragma: no cover - loop shutdown path
            print(f"[GrooveKatBot] failed to schedule next track: {exc}")

    vc.play(source, after=after)
    await refresh_panel(guild_id)


@bot.event
async def on_ready() -> None:
    print(f"[GrooveKatBot] Logged in as {bot.user} (id: {bot.user.id})")
    print("[GrooveKatBot] Ready. Use !play <url> or /play to stream audio.")
    try:
        if GUILD_ID:
            guild = discord.Object(id=int(GUILD_ID))
            bot.tree.copy_global_to(guild=guild)
            synced = await bot.tree.sync(guild=guild)
            print(f"[GrooveKatBot] Synced {len(synced)} slash command(s) to guild {GUILD_ID}.")
        else:
            synced = await bot.tree.sync()
            print(f"[GrooveKatBot] Synced {len(synced)} global slash command(s) (may take up to an hour to appear).")
    except Exception as exc:
        print(f"[GrooveKatBot] Slash sync skipped: {exc}")


@bot.event
async def on_command_error(ctx: commands.Context, error: commands.CommandError) -> None:
    if isinstance(error, commands.CommandNotFound):
        return
    if isinstance(error, commands.MissingRequiredArgument):
        await ctx.send(f"Missing argument: {error.param.name}")
    elif isinstance(error, commands.CommandInvokeError):
        await ctx.send(f"Error: {error.original}")
    else:
        await ctx.send(f"Error: {error}")


@bot.command(name="join", help="Join your voice channel.")
async def join(ctx: commands.Context) -> None:
    if not ctx.guild:
        return await ctx.send("Use this command inside a server.")
    if not ctx.author.voice or not ctx.author.voice.channel:
        return await ctx.send("You're not in a voice channel!")

    channel = ctx.author.voice.channel
    vc = get_vc(ctx.guild.id)
    if vc and vc.is_connected():
        await vc.move_to(channel)
    else:
        vc = await channel.connect()
    await ctx.send(f"Joined **{channel.name}** 🔊")


@bot.command(name="leave", aliases=["disconnect"], help="Leave the voice channel.")
async def leave(ctx: commands.Context) -> None:
    vc = get_vc(ctx.guild.id)
    if vc:
        queues.pop(ctx.guild.id, None)
        current.pop(ctx.guild.id, None)
        play_state.pop(ctx.guild.id, None)
        await vc.disconnect(force=True)
        data = panels.pop(ctx.guild.id, None)
        if data and data.get("message"):
            try:
                await data["message"].delete()
            except discord.HTTPException:
                pass
        await ctx.send("Left the voice channel. 👋")
    else:
        await ctx.send("I'm not in a voice channel.")


@bot.command(name="play", aliases=["p"],
             help="Play a URL: YouTube, radio, Spotify, Apple Music, etc.")
async def play(ctx: commands.Context, *, url: str) -> None:
    if not ctx.guild:
        return await ctx.send("Use this command inside a server.")

    vc = get_vc(ctx.guild.id)
    if not vc or not vc.is_connected():
        if not ctx.author.voice or not ctx.author.voice.channel:
            return await ctx.send("Join a voice channel first, then paste a URL.")
        vc = await ctx.author.voice.channel.connect()

    q = queues.setdefault(ctx.guild.id, deque())
    last_channel[ctx.guild.id] = ctx.channel
    panels.setdefault(ctx.guild.id, {})["channel"] = ctx.channel

    async with ctx.typing():
        try:
            tracks = await resolve_source(url, ctx.author)
        except Exception as exc:
            return await ctx.send(f"Couldn't load that URL: `{exc}`")

    if not tracks:
        return await ctx.send("No tracks found for that URL.")

    added = 0
    for t in tracks:
        q.append(t)
        added += 1

    if not (vc.is_playing() or vc.is_paused()):
        await play_next(ctx.guild.id, ctx.channel, vc)
    else:
        extra = f" and {added - 1} more" if added > 1 else ""
        await ctx.send(f"Queued **{tracks[0].title}**{extra} 🎵")


@bot.tree.command(name="play", description="Play a URL in voice (YouTube, radio, Spotify, Apple Music, etc.)")
async def play_slash(interaction: discord.Interaction, url: str) -> None:
    if not interaction.guild:
        return await interaction.response.send_message("Use this inside a server.", ephemeral=True)
    if not interaction.user.voice or not interaction.user.voice.channel:
        return await interaction.response.send_message("Join a voice channel first, then use /play.", ephemeral=True)

    await interaction.response.defer()

    vc = get_vc(interaction.guild.id)
    if not vc or not vc.is_connected():
        vc = await interaction.user.voice.channel.connect()

    q = queues.setdefault(interaction.guild.id, deque())
    last_channel[interaction.guild.id] = interaction.channel
    panels.setdefault(interaction.guild.id, {})["channel"] = interaction.channel

    try:
        tracks = await resolve_source(url, interaction.user)
    except Exception as exc:
        return await interaction.followup.send(f"Couldn't load that URL: `{exc}`")

    if not tracks:
        return await interaction.followup.send("No tracks found for that URL.")

    added = 0
    for t in tracks:
        q.append(t)
        added += 1

    if not (vc.is_playing() or vc.is_paused()):
        await play_next(interaction.guild.id, interaction.channel, vc)
    else:
        extra = f" and {added - 1} more" if added > 1 else ""
        await interaction.followup.send(f"Queued **{tracks[0].title}**{extra} 🎵")


@bot.command(name="skip", help="Skip the current track.")
async def skip(ctx: commands.Context) -> None:
    vc = get_vc(ctx.guild.id)
    if vc and (vc.is_playing() or vc.is_paused()):
        vc.stop()
        await ctx.send("Skipped ⏭️")
    else:
        await ctx.send("Nothing is playing right now.")


@bot.command(name="stop", help="Stop playback and clear the queue.")
async def stop(ctx: commands.Context) -> None:
    queues.get(ctx.guild.id, deque()).clear()
    current.pop(ctx.guild.id, None)
    play_state.pop(ctx.guild.id, None)
    vc = get_vc(ctx.guild.id)
    if vc and vc.is_playing():
        vc.stop()
    await refresh_panel(ctx.guild.id, cleared=True)
    await ctx.send("Stopped and cleared the queue. ⏹️")


@bot.command(name="pause", help="Pause playback.")
async def pause(ctx: commands.Context) -> None:
    vc = get_vc(ctx.guild.id)
    if vc and vc.is_playing():
        vc.pause()
        st = play_state.get(ctx.guild.id)
        if st:
            st["paused"] = True
            st["paused_at"] = time.time()
            st["offset"] = get_position(ctx.guild_id)
        await refresh_panel(ctx.guild.id)
        await ctx.send("Paused ⏸️")
    else:
        await ctx.send("Nothing is playing to pause.")


@bot.command(name="resume", help="Resume playback.")
async def resume(ctx: commands.Context) -> None:
    vc = get_vc(ctx.guild.id)
    if vc and vc.is_paused():
        vc.resume()
        st = play_state.get(ctx.guild.id)
        if st:
            st["paused"] = False
            st["offset"] = get_position(ctx.guild_id)
            st["start_time"] = time.time()
            st["paused_at"] = None
        await refresh_panel(ctx.guild.id)
        await ctx.send("Resumed ▶️")
    else:
        await ctx.send("Nothing is paused.")


@bot.command(name="queue", aliases=["q"], help="Show the current queue.")
async def queue_cmd(ctx: commands.Context) -> None:
    q = queues.get(ctx.guild.id)
    cur = current.get(ctx.guild.id)
    lines = []
    if cur:
        lines.append(f"**Now playing:** [{cur.title}]({cur.url})")
    if q:
        lines.append("**Up next:**")
        lines.extend(f"{i + 1}. {t.title}" for i, t in enumerate(q))
    await ctx.send("\n".join(lines) if lines else "The queue is empty.")


@bot.command(name="np", aliases=["nowplaying"], help="Show what's playing now.")
async def np_cmd(ctx: commands.Context) -> None:
    st = play_state.get(ctx.guild.id)
    if not st:
        return await ctx.send("Nothing is playing right now.")
    track = st["track"]
    embed = discord.Embed(
        title="Now Playing",
        url=track.url,
        description=f"Source: {track.source or 'Unknown'}",
        color=discord.Color.blurple(),
    )
    if track.thumbnail:
        embed.set_thumbnail(url=track.thumbnail)
    pos = get_position(ctx.guild_id)
    dur = track.duration or 0
    embed.add_field(
        name="Position",
        value=f"{progress_bar(pos, dur)}  {fmt_time(pos)} / {fmt_time(dur) if dur else '?'}",
        inline=False,
    )
    if track.requester:
        embed.set_footer(text=f"Requested by {track.requester.display_name}")
    await ctx.send(embed=embed)


def main() -> None:
    if not TOKEN or TOKEN == "your_bot_token_here":
        raise SystemExit(
            "Set DISCORD_TOKEN in .env (copy .env.example to .env and paste your bot token)."
        )
    bot.run(TOKEN)


if __name__ == "__main__":
    main()
