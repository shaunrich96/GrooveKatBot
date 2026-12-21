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

Spotify / Apple Music notes:
  * Those services' audio is DRM-protected and cannot be streamed directly.
  * GrooveKatBot resolves the URL to track metadata via the public APIs, then
    searches YouTube for the matching audio and streams that.
  * Spotify requires SPOTIFY_CLIENT_ID + SPOTIFY_CLIENT_SECRET in .env.
  * Apple Music uses the public iTunes Search API (no credentials needed).
"""

import asyncio
import json
import os
import re
import sys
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

FFMPEG_OPTIONS = {
    "before_options": "-reconnect 1 -reconnect_streamed 1 -reconnect_delay_max 5 -nostdin",
    "options": "-vn",
}

YTDL_OPTIONS = {
    "format": "bestaudio/best",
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

    # 1) Try lookup by the numeric ID embedded in the URL
    m = APPLE_ID_RE.search(url)
    if m:
        try:
            res = await asyncio.get_event_loop().run_in_executor(
                None, lambda: _itunes_get({"id": m.group(1), "entity": "song", "limit": 50}))
            queries = _itunes_track_queries(res)
        except Exception:
            pass

    # 2) Fallback: term search from a readable path segment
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


# --- Track model / resolution ----------------------------------------------
@dataclass
class Track:
    title: str
    url: str
    stream_url: str
    requester: discord.Member | None


queues: dict[int, deque[Track]] = {}
current: dict[int, Track] = {}

MAX_PLAYLIST_TRACKS = 50


async def extract_track(url: str, requester: discord.Member | None) -> Track:
    """Resolve a direct URL to a playable stream URL using yt-dlp."""

    def _extract() -> dict:
        with yt_dlp.YoutubeDL(YTDL_OPTIONS) as ydl:
            info = ydl.extract_info(url, download=False)
        if info.get("entries"):
            info = info["entries"][0]
        return info

    info = await asyncio.get_event_loop().run_in_executor(None, _extract)
    return Track(
        title=info.get("title", "Unknown title"),
        url=info.get("webpage_url") or url,
        stream_url=info["url"],
        requester=requester,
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
        return tracks

    if APPLE_MUSIC_RE.search(url):
        queries = await apple_music_queries(url)
        if not queries:
            raise ValueError("No Apple Music tracks found for that URL.")
        tracks = []
        for q in queries[:MAX_PLAYLIST_TRACKS]:
            tracks.append(await track_from_query(q, requester))
        return tracks

    # Default: direct URL via yt-dlp (YouTube, radio stream, etc.)
    return [await extract_track(url, requester)]


def get_vc(guild_id: int) -> discord.VoiceClient | None:
    for vc in bot.voice_clients:
        if vc.guild.id == guild_id:
            return vc
    return None


async def play_next(ctx: commands.Context, vc: discord.VoiceClient) -> None:
    guild_id = ctx.guild.id
    q = queues.get(guild_id)
    if not q:
        current.pop(guild_id, None)
        return

    track = q.popleft()
    current[guild_id] = track

    source = discord.FFmpegPCMAudio(track.stream_url, **FFMPEG_OPTIONS)

    def after(error: Exception | None) -> None:
        if error:
            print(f"[GrooveKatBot] playback error: {error}")
        try:
            fut = asyncio.run_coroutine_threadsafe(play_next(ctx, vc), bot.loop)
            fut.result(timeout=5)
        except Exception as exc:  # pragma: no cover - loop shutdown path
            print(f"[GrooveKatBot] failed to schedule next track: {exc}")

    vc.play(source, after=after)

    embed = discord.Embed(
        title="Now Playing",
        description=f"[{track.title}]({track.url})",
        color=discord.Color.green(),
    )
    if track.requester:
        embed.set_footer(text=f"Requested by {track.requester.display_name}")
    await ctx.send(embed=embed)


@bot.event
async def on_ready() -> None:
    print(f"[GrooveKatBot] Logged in as {bot.user} (id: {bot.user.id})")
    print("[GrooveKatBot] Ready. Use !play <url> to stream audio.")
    try:
        synced = await bot.tree.sync()
        print(f"[GrooveKatBot] Synced {len(synced)} slash command(s).")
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
        await vc.disconnect(force=True)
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
        await play_next(ctx, vc)
    else:
        extra = f" and {added - 1} more" if added > 1 else ""
        await ctx.send(f"Queued **{tracks[0].title}**{extra} 🎵")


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
    vc = get_vc(ctx.guild.id)
    if vc and vc.is_playing():
        vc.stop()
    await ctx.send("Stopped and cleared the queue. ⏹️")


@bot.command(name="pause", help="Pause playback.")
async def pause(ctx: commands.Context) -> None:
    vc = get_vc(ctx.guild.id)
    if vc and vc.is_playing():
        vc.pause()
        await ctx.send("Paused ⏸️")
    else:
        await ctx.send("Nothing is playing to pause.")


@bot.command(name="resume", help="Resume playback.")
async def resume(ctx: commands.Context) -> None:
    vc = get_vc(ctx.guild.id)
    if vc and vc.is_paused():
        vc.resume()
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
    cur = current.get(ctx.guild.id)
    if not cur:
        return await ctx.send("Nothing is playing right now.")
    embed = discord.Embed(
        title="Now Playing",
        description=f"[{cur.title}]({cur.url})",
        color=discord.Color.blurple(),
    )
    if cur.requester:
        embed.set_footer(text=f"Requested by {cur.requester.display_name}")
    await ctx.send(embed=embed)


def main() -> None:
    if not TOKEN or TOKEN == "your_bot_token_here":
        raise SystemExit(
            "Set DISCORD_TOKEN in .env (copy .env.example to .env and paste your bot token)."
        )
    bot.run(TOKEN)


if __name__ == "__main__":
    main()
