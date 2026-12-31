"""Deterministic Python DSP + FFmpeg audio builder for WormWake Phase 6.

Generates 36 validated assets under Assets/Audio/:
  - 7 Stereo 44.1 kHz OGG Vorbis music loops (5 phase-synced 116 BPM adaptive stems + Boss + Menu)
  - 2 Stereo 44.1 kHz OGG Vorbis ambience loops (Desert Wind + Oasis Pool)
  - 27 Mono 44.1 kHz 16-bit WAV SFX (Surf, Combat, Mabel/Boss, Pickups/World, UI)

Layers verified CC0 shared-library originals (read-only), verified Openverse clips (if fetched),
and Fish Audio s3-pro-free vocal cues (if generated) with warm handmade DSP synthesis.
"""
import json
import os
import subprocess
import numpy as np
from scipy import signal

SR = 44100
ROOT = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(ROOT, "..", ".."))
AUDIO_ROOT = os.path.join(PROJECT_ROOT, "Assets", "Audio")
TMP_DIR = os.path.join(ROOT, "_tmp")
LIB_ROOT = r"D:\Gen GSAP\reusable_asset_library"
GEN_GSAP_ROOT = r"D:\Gen GSAP"

os.makedirs(TMP_DIR, exist_ok=True)
for sub in ("Music", "Ambience", "SFX/Surf", "SFX/Combat", "SFX/Mabel", "SFX/Pickups", "SFX/UI"):
    os.makedirs(os.path.join(AUDIO_ROOT, sub), exist_ok=True)

RNG = np.random.default_rng(20261230)

# Approved CC0 1.0 originals (NEVER modified on disk)
LIB_CLIPS = {
    "wind": os.path.join(LIB_ROOT, "02_audio", "ambience", "SFX-0066_gentle-outdoor-wind_v001.mp3"),
    "sand": os.path.join(LIB_ROOT, "02_audio", "sound_effects", "foley", "SFX-0092_granular-sand-pour-on-slate_v001.mp3"),
    "birds": os.path.join(LIB_ROOT, "02_audio", "ambience", "SFX-0083_morning-forest-birds_v001.mp3"),
    "water": os.path.join(LIB_ROOT, "02_audio", "sound_effects", "science", "SFX-0076_chemistry-beaker-bubbles_v001.mp3"),
    "drum_thump": os.path.join(LIB_ROOT, "02_audio", "sound_effects", "impacts", "SFX-0078_warm-cinematic-drum-thump_v001.mp3"),
    "bubble_pop": os.path.join(LIB_ROOT, "02_audio", "sound_effects", "cartoon", "SFX-0038_wet-bubble-pop_v001.mp3"),
    "reward_bell": os.path.join(LIB_ROOT, "02_audio", "sound_effects", "celebration", "SFX-0064_positive-reward-ding_v001.mp3"),
    "ui_pop": os.path.join(GEN_GSAP_ROOT, "audio", "v001_fx03_pop.mp3"),
    "metal_clink": os.path.join(GEN_GSAP_ROOT, "audio", "v001_fx04_metal_clink.mp3"),
}


def decode_audio(path: str, channels: int = 1) -> np.ndarray | None:
    if not path or not os.path.exists(path):
        return None
    raw = subprocess.check_output([
        "ffmpeg", "-hide_banner", "-loglevel", "error", "-i", path,
        "-ac", str(channels), "-ar", str(SR), "-f", "f32le", "-",
    ])
    arr = np.frombuffer(raw, dtype="<f4").copy()
    if channels == 2:
        arr = arr.reshape(-1, 2)
    return arr


def load_fish_cue(cue_id: str) -> np.ndarray | None:
    p = os.path.join(ROOT, "raw_fish", f"{cue_id}.wav")
    return decode_audio(p, channels=1)


def load_openverse_slot(slot: str) -> np.ndarray | None:
    ov_json = os.path.join(ROOT, "openverse_verified.json")
    if not os.path.exists(ov_json):
        return None
    for rec in json.load(open(ov_json, encoding="utf-8")):
        if rec.get("slot") == slot and rec.get("approved") and rec.get("local_path"):
            return decode_audio(rec["local_path"], channels=1)
    return None


def lowpass(x: np.ndarray, cutoff: float, order: int = 4) -> np.ndarray:
    b, a = signal.butter(order, min(cutoff, SR * 0.45) / (SR * 0.5), btype="low")
    return signal.filtfilt(b, a, x, axis=0) if x.shape[0] > 32 else x


def highpass(x: np.ndarray, cutoff: float, order: int = 3) -> np.ndarray:
    b, a = signal.butter(order, max(20.0, cutoff) / (SR * 0.5), btype="high")
    return signal.filtfilt(b, a, x, axis=0) if x.shape[0] > 32 else x


def bandpass(x: np.ndarray, lo: float, hi: float, order: int = 3) -> np.ndarray:
    b, a = signal.butter(order, [max(20.0, lo) / (SR * 0.5), min(hi, SR * 0.45) / (SR * 0.5)], btype="band")
    return signal.filtfilt(b, a, x, axis=0) if x.shape[0] > 32 else x


def soft_norm(x: np.ndarray, peak: float = 0.78) -> np.ndarray:
    m = float(np.max(np.abs(x))) if x.size else 0.0
    if m < 1e-6:
        return x
    return (x / m) * peak


def extract_hit(clip: np.ndarray | None, max_dur_s: float, fade_out_s: float = 0.05) -> np.ndarray | None:
    if clip is None or clip.size == 0:
        return None
    peak = float(np.max(np.abs(clip)))
    if peak < 1e-6:
        return None
    hits = np.flatnonzero(np.abs(clip) > 0.05 * peak)
    start = max(0, int(hits[0]) - 128) if hits.size else 0
    max_n = max(1, int(SR * max_dur_s))
    seg = clip[start:start + max_n].astype(np.float32, copy=True)
    n = seg.shape[0]
    if n == 0:
        return None
    fi = min(int(SR * 0.004), n // 4)
    fo = min(int(SR * fade_out_s), n // 2)
    if fi > 1:
        seg[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32)
    if fo > 1:
        seg[-fo:] *= np.linspace(1.0, 0.0, fo, dtype=np.float32)
    return soft_norm(seg, 0.85)


def add_at(buf: np.ndarray, clip: np.ndarray, idx: int, gain: float = 1.0):
    if clip is None or buf.size == 0:
        return
    if idx < 0:
        clip = clip[-idx:]
        idx = 0
    end = min(buf.shape[0], idx + clip.shape[0])
    n = end - idx
    if n > 0:
        buf[idx:end] += clip[:n] * gain


def add_stereo_at(buf: np.ndarray, mono_clip: np.ndarray, idx: int, gain: float = 1.0, pan: float = 0.0):
    if mono_clip is None or mono_clip.size == 0:
        return
    ang = (np.clip(pan, -1.0, 1.0) + 1.0) * (np.pi * 0.25)
    gl, gr = np.cos(ang) * gain, np.sin(ang) * gain
    n_total = buf.shape[0]
    pos = idx % n_total
    clip = mono_clip
    # Wrap cleanly around loop boundary for seamless musical tails!
    first = min(clip.shape[0], n_total - pos)
    buf[pos:pos + first, 0] += clip[:first] * gl
    buf[pos:pos + first, 1] += clip[:first] * gr
    rem = clip.shape[0] - first
    if rem > 0:
        r = min(rem, n_total)
        buf[:r, 0] += clip[first:first + r] * gl
        buf[:r, 1] += clip[first:first + r] * gr


def make_seamless_loop(arr: np.ndarray, xfade_s: float = 0.35) -> np.ndarray:
    """Equal-power wrap-around crossfade guaranteeing tiny seamDelta."""
    n_fade = min(int(SR * xfade_s), arr.shape[0] // 6)
    if n_fade < 16:
        return arr
    theta = np.linspace(0.0, np.pi * 0.5, n_fade, dtype=np.float32)
    if arr.ndim == 2:
        fade_in = np.sin(theta)[:, None]
        fade_out = np.cos(theta)[:, None]
    else:
        fade_in = np.sin(theta)
        fade_out = np.cos(theta)
    out = arr[:-n_fade].copy()
    tail = arr[-n_fade:]
    out[:n_fade] = out[:n_fade] * fade_in + tail * fade_out
    return out


def tile_to_length(src: np.ndarray, target_len: int, xfade_s: float = 0.45) -> np.ndarray:
    if src is None or src.shape[0] == 0:
        return np.zeros(target_len, dtype=np.float32)
    if src.shape[0] >= target_len + int(SR * xfade_s):
        return make_seamless_loop(src[:target_len + int(SR * xfade_s)], xfade_s)
    out = src.copy()
    xf = min(int(SR * xfade_s), src.shape[0] // 4)
    while out.shape[0] < target_len + xf:
        theta = np.linspace(0.0, np.pi * 0.5, xf, dtype=np.float32)
        if src.ndim == 2:
            fi, fo = np.sin(theta)[:, None], np.cos(theta)[:, None]
        else:
            fi, fo = np.sin(theta), np.cos(theta)
        joined = np.zeros((out.shape[0] + src.shape[0] - xf,) + src.shape[1:], dtype=np.float32)
        joined[:out.shape[0] - xf] = out[:-xf]
        joined[out.shape[0] - xf:out.shape[0]] = out[-xf:] * fo + src[:xf] * fi
        joined[out.shape[0]:] = src[xf:]
        out = joined
    return make_seamless_loop(out[:target_len + xf], xfade_s)


def write_wav_raw(path: str, samples: np.ndarray):
    s = np.clip(samples, -1.0, 1.0).astype("<f4")
    channels = 2 if s.ndim == 2 else 1
    subprocess.run([
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-f", "f32le", "-ar", str(SR), "-ac", str(channels), "-i", "-",
        "-c:a", "pcm_s16le", path,
    ], input=s.tobytes(), check=True)


def export_master_sfx(rel_path: str, mono: np.ndarray, target_lufs: float = -16.0):
    raw_p = os.path.join(TMP_DIR, "sfx_tmp.wav")
    out_p = os.path.join(AUDIO_ROOT, rel_path)
    mono = np.asarray(mono, dtype=np.float32)
    mono = mono - float(np.mean(mono))
    mono = soft_norm(mono, 0.72)
    write_wav_raw(raw_p, mono)
    # level=false prevents alimiter from boosting transients back up to 0 dBFS; keep true peak <= -1.5 dBTP.
    af = f"highpass=f=35,alimiter=limit=0.75:level=false:attack=2:release=40,aresample={SR}"
    if mono.shape[0] / SR >= 0.8:
        af = f"highpass=f=35,loudnorm=I={target_lufs}:TP=-2.0:LRA=8,alimiter=limit=0.75:level=false:attack=2:release=40,aresample={SR}"
    subprocess.check_call([
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-i", raw_p, "-af", af, "-ac", "1", "-ar", str(SR), "-c:a", "pcm_s16le", out_p,
    ])


def export_master_loop_ogg(rel_path: str, stereo: np.ndarray, target_gain: float = 0.72, is_ambience: bool = False):
    raw_p = os.path.join(TMP_DIR, "loop_tmp.wav")
    out_p = os.path.join(AUDIO_ROOT, rel_path)
    st = np.asarray(stereo, dtype=np.float32)
    st -= np.mean(st, axis=0, keepdims=True)
    # RMS-balance loops gently while preserving sample-exact loop seam (no dynamic loudnorm pumping!)
    rms = float(np.sqrt(np.mean(st ** 2))) + 1e-6
    desired_rms = 0.085 if is_ambience else 0.14
    st = st * min(desired_rms / rms, target_gain / (float(np.max(np.abs(st))) + 1e-6))
    peak = float(np.max(np.abs(st)))
    if peak > 0.79:
        st *= 0.79 / peak
    write_wav_raw(raw_p, st)
    subprocess.check_call([
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-i", raw_p, "-ac", "2", "-ar", str(SR),
        "-c:a", "libvorbis", "-q:a", "6", out_p,
    ])


# ---------- Handmade Desert Instruments (Pure DSP) ----------

def note_hz(midi: float) -> float:
    return 440.0 * (2.0 ** ((midi - 69.0) / 12.0))


def synth_doum(dur: float = 0.30, freq: float = 98.0) -> np.ndarray:
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    f_env = freq * (1.0 + 0.85 * np.exp(-t * 36.0))
    ph = 2.0 * np.pi * np.cumsum(f_env) / SR
    body = np.sin(ph) * np.exp(-t * 10.5)
    click = bandpass(RNG.normal(0, 1, t.shape).astype(np.float32), 200, 1800) * np.exp(-t * 75.0) * 0.25
    return soft_norm(body + click, 0.9)


def synth_tek(dur: float = 0.13, freq: float = 640.0) -> np.ndarray:
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    ring = np.sin(2.0 * np.pi * freq * t) * np.exp(-t * 38.0) * 0.45
    skin = bandpass(RNG.normal(0, 1, t.shape).astype(np.float32), 1400, 4800) * np.exp(-t * 58.0)
    return soft_norm(ring + skin, 0.72)


def synth_clap(dur: float = 0.18) -> np.ndarray:
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float32) / SR
    noise = bandpass(RNG.normal(0, 1, n).astype(np.float32), 950, 3900)
    env = np.zeros(n, dtype=np.float32)
    for d in (0.0, 0.011, 0.023):
        dt = t - d
        env += np.where(dt >= 0, np.exp(-dt * 120.0), 0.0)
    env += np.exp(-t * 24.0) * 0.55
    return soft_norm(noise * env, 0.75)


def synth_oud_pluck(midi: float, dur: float = 0.85) -> np.ndarray:
    """Warm Karplus-Strong plucked oud string."""
    f = note_hz(midi)
    n = int(SR * dur)
    period = max(8, int(SR / f))
    exc = lowpass(RNG.normal(0, 1, period).astype(np.float32), 2600)
    buf = np.zeros(n, dtype=np.float32)
    buf[:period] = exc
    damp = 0.992
    for i in range(period, n):
        buf[i] = damp * 0.5 * (buf[i - period] + buf[i - period - 1])
    t = np.arange(n, dtype=np.float32) / SR
    # Double-course shimmer typical of oud
    det = np.sin(2.0 * np.pi * f * 1.003 * t) * np.exp(-t * 4.8) * 0.22
    out = lowpass(buf, 3400) + det
    fade = np.minimum(1.0, (n - np.arange(n)) / (SR * 0.04))
    return soft_norm(out * fade, 0.75)


def synth_tuba(midi: float, dur: float = 0.42) -> np.ndarray:
    """Playful warm brass tuba tone (fundamental + warm low harmonics)."""
    f = note_hz(midi)
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    vib = 1.0 + 0.004 * np.sin(2.0 * np.pi * 5.0 * t)
    ph = 2.0 * np.pi * np.cumsum(f * vib) / SR
    raw = np.sin(ph) + 0.52 * np.sin(2 * ph) + 0.24 * np.sin(3 * ph) + 0.09 * np.sin(4 * ph)
    env = (1.0 - np.exp(-t * 55.0)) * np.exp(-t * 5.5) * np.minimum(1.0, (dur - t) / 0.04)
    return soft_norm(lowpass(raw * env, 900), 0.85)


def synth_whistle(midi: float, dur: float = 0.46) -> np.ndarray:
    """Joyful airy desert whistle melody."""
    f = note_hz(midi)
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    glide = 1.0 - 0.04 * np.exp(-t * 28.0) + 0.012 * np.sin(2.0 * np.pi * 5.8 * t)
    ph = 2.0 * np.pi * np.cumsum(f * glide) / SR
    tone = np.sin(ph) + 0.14 * np.sin(2 * ph)
    breath = bandpass(RNG.normal(0, 1, t.shape).astype(np.float32), f * 0.85, f * 1.35) * 0.14
    env = (1.0 - np.exp(-t * 26.0)) * np.minimum(1.0, (dur - t) / 0.06)
    return soft_norm((tone + breath) * env, 0.72)


def synth_hum(midi: float, dur: float = 0.55) -> np.ndarray:
    """Mabel's cozy low humming voice for Worm Ride."""
    f = note_hz(midi)
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    vib = 1.0 + 0.010 * np.sin(2.0 * np.pi * 4.5 * t)
    ph = 2.0 * np.pi * np.cumsum(f * vib) / SR
    raw = np.sin(ph) + 0.35 * np.sin(2 * ph) + 0.12 * np.sin(3 * ph)
    env = (1.0 - np.exp(-t * 18.0)) * np.minimum(1.0, (dur - t) / 0.08)
    # Soft nasal formant filter
    return soft_norm(bandpass(raw, 200, 950) * env + raw * env * 0.25, 0.78)


# ---------- Build Music Loops ----------

def build_adaptive_stems():
    # Exact 116 BPM, 8 bars (32 beats) — all 5 stems share IDENTICAL sample count for sample-accurate sync!
    bpm = 116.0
    beat_s = 60.0 / bpm
    total_beats = 32
    n_samples = int(round(total_beats * beat_s * SR))
    step_s = beat_s / 2.0  # 8th-note grid (64 steps)

    safe = np.zeros((n_samples, 2), dtype=np.float32)
    rumble = np.zeros((n_samples, 2), dtype=np.float32)
    teeth = np.zeros((n_samples, 2), dtype=np.float32)
    storm = np.zeros((n_samples, 2), dtype=np.float32)
    hum = np.zeros((n_samples, 2), dtype=np.float32)

    doum = synth_doum(0.32, 92.0)
    tek = synth_tek(0.12, 680.0)
    ka = synth_tek(0.11, 860.0)
    clap = synth_clap(0.18)
    ov_drum = extract_hit(load_openverse_slot("hand_drum"), 0.24, 0.05)
    ov_clap = extract_hit(load_openverse_slot("hand_clap"), 0.20, 0.05)
    ov_brass_raw = extract_hit(load_openverse_slot("tuba_brass"), 0.45, 0.08)
    ov_brass = lowpass(ov_brass_raw, 1400) if ov_brass_raw is not None else None

    # D Hijaz / Dorian playful desert motif (MIDI)
    tuba_bass_bar = [
        (0, 38), (3, 45), (4, 38), (6, 41),
        (8, 38), (11, 45), (12, 43), (14, 41),
    ]
    oud_riff_bar = [
        (0, 62), (2, 65), (3, 66), (4, 69), (6, 66), (7, 65),
        (8, 62), (10, 69), (12, 67), (13, 66), (14, 65),
    ]
    whistle_melody = [
        (0, 74, 2), (2, 77, 1), (3, 78, 1), (4, 81, 3), (7, 78, 1),
        (8, 77, 2), (10, 74, 2), (12, 73, 2), (14, 74, 2),
        (16, 74, 2), (18, 81, 2), (20, 82, 2), (22, 81, 2),
        (24, 78, 2), (26, 77, 2), (28, 74, 4),
    ]
    hum_melody = [
        (0, 50, 2), (2, 53, 1), (3, 54, 1), (4, 57, 3), (7, 54, 1),
        (8, 53, 2), (10, 50, 2), (12, 49, 2), (14, 50, 2),
        (16, 50, 2), (18, 57, 2), (20, 58, 2), (22, 57, 2),
        (24, 54, 2), (26, 53, 2), (28, 50, 4),
    ]

    # Maqsum-inspired playful desert percussion
    for step in range(total_beats * 2):
        idx = int(round(step * step_s * SR))
        s8 = step % 8
        # Safe: warm light hand drums
        if s8 in (0, 2):
            add_stereo_at(safe, doum, idx, 0.72, -0.08)
        elif s8 in (3, 7):
            add_stereo_at(safe, tek, idx, 0.36, 0.25)
        elif s8 == 5:
            add_stereo_at(safe, ka, idx, 0.24, -0.3)
        if ov_drum is not None and s8 == 0:
            add_stereo_at(safe, ov_drum, idx, 0.22, 0.08)

        # Teeth: driving claps + extra percussion energy
        if s8 in (2, 6):
            add_stereo_at(teeth, clap, idx, 0.65, 0.15 if s8 == 2 else -0.15)
            if ov_clap is not None:
                add_stereo_at(teeth, ov_clap, idx, 0.24, -0.12 if s8 == 2 else 0.12)
        if s8 in (0, 3, 4, 6):
            add_stereo_at(teeth, doum, idx, 0.42, 0.0)
        if ov_drum is not None and s8 == 4:
            add_stereo_at(teeth, ov_drum, idx, 0.18, -0.10)
        if s8 in (1, 5, 7):
            add_stereo_at(teeth, ka, idx, 0.34, -0.35 if s8 == 1 else 0.35)

    for rep in range(4):
        base_step = rep * 16
        if ov_brass is not None:
            add_stereo_at(rumble, ov_brass, int(round(base_step * step_s * SR)), 0.22, 0.12)
        for off, midi in tuba_bass_bar:
            idx = int(round((base_step + off) * step_s * SR))
            t_note = synth_tuba(midi, beat_s * 0.85)
            add_stereo_at(rumble, t_note, idx, 0.78, -0.1)
            add_stereo_at(teeth, synth_tuba(midi + 12, beat_s * 0.42), idx, 0.26, 0.22)
        for off, midi in oud_riff_bar:
            idx = int(round((base_step + off) * step_s * SR))
            o_note = synth_oud_pluck(midi, 0.65)
            pan = -0.35 if off % 4 == 0 else 0.35
            add_stereo_at(teeth, o_note, idx, 0.56, pan)

    for beat, midi, dur_beats in whistle_melody:
        idx = int(round(beat * beat_s * SR))
        w = synth_whistle(midi, dur_beats * beat_s * 0.92)
        o = synth_oud_pluck(midi - 12, dur_beats * beat_s * 1.1)
        add_stereo_at(storm, w, idx, 0.64, 0.18)
        add_stereo_at(storm, o, idx, 0.44, -0.25)

    for beat, midi, dur_beats in hum_melody:
        idx = int(round(beat * beat_s * SR))
        h = synth_hum(midi, dur_beats * beat_s * 0.96)
        add_stereo_at(hum, h, idx, 0.80, 0.0)
        if beat % 4 == 0:
            add_stereo_at(hum, synth_doum(0.28, 86.0), idx, 0.28, 0.0)

    # Tiny endpoint taper ensures clean loop stitch without changing exact sample length
    def finalize_stem(arr: np.ndarray) -> np.ndarray:
        k = 256
        ramp = np.linspace(0.0, 1.0, k, dtype=np.float32)[:, None]
        # Blend last k samples smoothly into first k samples
        out = arr.copy()
        out[:k] = out[:k] * ramp + arr[-k:] * (1.0 - ramp)
        out[-k:] *= np.linspace(1.0, 0.2, k, dtype=np.float32)[:, None]
        return out

    export_master_loop_ogg("Music/MUS_Stem_Safe.ogg", finalize_stem(safe))
    export_master_loop_ogg("Music/MUS_Stem_Rumble.ogg", finalize_stem(rumble))
    export_master_loop_ogg("Music/MUS_Stem_Teeth.ogg", finalize_stem(teeth))
    export_master_loop_ogg("Music/MUS_Stem_Storm.ogg", finalize_stem(storm))
    export_master_loop_ogg("Music/MUS_Stem_WormRideHum.ogg", finalize_stem(hum))


def build_boss_and_menu_music():
    # Boss 1: The Toll Crab (128 BPM, 32 beats = 15.0s)
    beat_s = 60.0 / 128.0
    n_boss = int(round(32 * beat_s * SR))
    boss = np.zeros((n_boss, 2), dtype=np.float32)
    doum = synth_doum(0.28, 84.0)
    tek = synth_tek(0.10, 740.0)
    clap = synth_clap(0.14)
    for st in range(64):
        idx = int(round(st * (beat_s * 0.5) * SR))
        if st % 2 == 0:
            add_stereo_at(boss, doum, idx, 0.68, 0.0)
        if st % 4 == 2:
            add_stereo_at(boss, clap, idx, 0.58, 0.2)
        if st % 2 == 1:
            add_stereo_at(boss, tek, idx, 0.35, -0.3)
    brass_seq = [(0, 40), (2, 40), (3, 43), (4, 46), (6, 43), (8, 40), (10, 39), (12, 40), (14, 47)]
    for bar in range(2):
        for off, m in brass_seq:
            idx = int(round((bar * 16 + off) * (beat_s * 0.5) * SR))
            add_stereo_at(boss, synth_tuba(m, beat_s * 0.65), idx, 0.72, -0.15)
            add_stereo_at(boss, synth_oud_pluck(m + 24, 0.45), idx, 0.45, 0.28)
    k = 256
    ramp = np.linspace(0.0, 1.0, k, dtype=np.float32)[:, None]
    boss[:k] = boss[:k] * ramp + boss[-k:] * (1.0 - ramp)
    boss[-k:] *= np.linspace(1.0, 0.2, k, dtype=np.float32)[:, None]
    export_master_loop_ogg("Music/MUS_Boss_TollCrab.ogg", boss)

    # Last Well Menu (96 BPM, 32 beats = 20.0s, calm warm oasis oud)
    m_beat = 60.0 / 96.0
    n_menu = int(round(32 * m_beat * SR))
    menu = np.zeros((n_menu, 2), dtype=np.float32)
    chords = [
        (0, [50, 57, 62, 65]),
        (8, [53, 57, 60, 65]),
        (16, [55, 58, 62, 67]),
        (24, [52, 57, 61, 64]),
    ]
    for b, notes in chords:
        for i, m in enumerate(notes):
            idx = int(round((b + i * 0.5) * m_beat * SR))
            add_stereo_at(menu, synth_oud_pluck(m, 1.8), idx, 0.45, -0.3 + i * 0.2)
        for st in (0, 3, 6):
            idx = int(round((b + st) * m_beat * SR))
            add_stereo_at(menu, synth_doum(0.32, 102.0), idx, 0.28 if st == 0 else 0.16, 0.0)
    mel = [(2, 74), (5, 72), (7, 69), (10, 72), (13, 74), (18, 77), (21, 74), (25, 73), (28, 74)]
    for b, m in mel:
        idx = int(round(b * m_beat * SR))
        add_stereo_at(menu, synth_whistle(m, m_beat * 1.6), idx, 0.26, 0.25)
    menu[:k] = menu[:k] * ramp + menu[-k:] * (1.0 - ramp)
    menu[-k:] *= np.linspace(1.0, 0.2, k, dtype=np.float32)[:, None]
    export_master_loop_ogg("Music/MUS_Menu_LastWell.ogg", menu)


# ---------- Build Ambience Loops ----------

def build_ambience_loops():
    target_n = int(20.0 * SR)
    # Desert Wind: CC0 wind + CC0 sand + Openverse wind (if verified)
    wind = decode_audio(LIB_CLIPS["wind"], 2)
    sand = decode_audio(LIB_CLIPS["sand"], 1)
    ov_wind = load_openverse_slot("desert_wind")

    bed = np.zeros((target_n, 2), dtype=np.float32)
    if wind is not None:
        bed += tile_to_length(wind, target_n, 0.6) * 0.58
    if sand is not None:
        sm = tile_to_length(sand, target_n, 0.6) * 0.22
        bed[:, 0] += sm
        bed[:, 1] += np.roll(sm, 1200)
    if ov_wind is not None:
        ow = tile_to_length(ov_wind, target_n, 0.6) * 0.28
        bed[:, 0] += ow
        bed[:, 1] += np.roll(ow, 800)
    if np.max(np.abs(bed)) < 0.01:
        n = bandpass(RNG.normal(0, 1, (target_n, 2)).astype(np.float32), 180, 900)
        bed = make_seamless_loop(n, 0.6)
    export_master_loop_ogg("Ambience/AMB_DesertWind.ogg", bed, target_gain=0.45, is_ambience=True)

    # Oasis Pool: CC0 birds + CC0 water + soft wind
    birds = decode_audio(LIB_CLIPS["birds"], 2)
    water = decode_audio(LIB_CLIPS["water"], 1)
    oasis = np.zeros((target_n, 2), dtype=np.float32)
    if birds is not None:
        oasis += tile_to_length(birds, target_n, 0.6) * 0.45
    if water is not None:
        wm = tile_to_length(water, target_n, 0.6) * 0.28
        oasis[:, 0] += wm
        oasis[:, 1] += np.roll(wm, 900)
    if wind is not None:
        oasis += tile_to_length(wind, target_n, 0.6) * 0.18
    export_master_loop_ogg("Ambience/AMB_OasisPool.ogg", oasis, target_gain=0.42, is_ambience=True)


# ---------- Build 27 Mono 44.1 kHz SFX ----------

def synth_vocal_formant(f0_start: float, f0_end: float, dur: float, f1: float, f2: float) -> np.ndarray:
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    f0 = np.linspace(f0_start, f0_end, t.shape[0])
    ph = 2.0 * np.pi * np.cumsum(f0) / SR
    saw = signal.sawtooth(ph)
    out = bandpass(saw, max(120.0, f1 - 120), f1 + 140) * 0.7 + bandpass(saw, max(300.0, f2 - 200), f2 + 250) * 0.4
    env = (1.0 - np.exp(-t * 45.0)) * np.exp(-t * 5.0)
    return soft_norm(out * env, 0.85)


def build_all_sfx():
    sand = decode_audio(LIB_CLIPS["sand"], 1)
    drum_thump = decode_audio(LIB_CLIPS["drum_thump"], 1)
    bubble_pop = decode_audio(LIB_CLIPS["bubble_pop"], 1)
    reward_bell = decode_audio(LIB_CLIPS["reward_bell"], 1)
    ui_pop = decode_audio(LIB_CLIPS["ui_pop"], 1)
    metal_clink = decode_audio(LIB_CLIPS["metal_clink"], 1)

    fish_bleh = load_fish_cue("fish_mabel_bleh")
    fish_mmf = load_fish_cue("fish_faceplant_mmf")
    fish_sneeze = load_fish_cue("fish_mabel_sneeze")
    ov_drum = extract_hit(load_openverse_slot("hand_drum"), 0.24, 0.05)
    ov_clap = extract_hit(load_openverse_slot("hand_clap"), 0.20, 0.05)
    ov_brass_raw = extract_hit(load_openverse_slot("tuba_brass"), 0.55, 0.10)
    ov_brass = lowpass(ov_brass_raw, 1200) if ov_brass_raw is not None else None

    # 1. Surf (4)
    t = np.arange(int(SR * 0.28), dtype=np.float32) / SR
    swish = bandpass(RNG.normal(0, 1, t.shape).astype(np.float32), 700, 3200) * np.sin(np.pi * np.clip(t / 0.22, 0, 1))
    tone = np.sin(2.0 * np.pi * 440.0 * t) * np.exp(-t * 14.0) * 0.48
    if sand is not None:
        add_at(swish, sand[:t.shape[0]] * 0.35, 0)
    export_master_sfx("SFX/Surf/SFX_Surf_CleanLanding.wav", swish * 0.58 + tone)

    t = np.arange(int(SR * 0.16), dtype=np.float32) / SR
    plain = synth_doum(0.16, 130.0) * 0.55 + bandpass(RNG.normal(0, 1, t.shape).astype(np.float32), 400, 1600) * np.exp(-t * 28.0) * 0.4
    export_master_sfx("SFX/Surf/SFX_Surf_PlainLanding.wav", plain)

    t = np.arange(int(SR * 0.30), dtype=np.float32) / SR
    gust = bandpass(RNG.normal(0, 1, t.shape).astype(np.float32), 500, 2600) * np.sin(np.pi * t / 0.30)
    whist = synth_whistle(74, 0.26) * 0.55
    add_at(gust, whist, 0, 0.7)
    export_master_sfx("SFX/Surf/SFX_Surf_Gust.wav", gust)

    fp = np.zeros(int(SR * 0.48), dtype=np.float32)
    add_at(fp, lowpass(synth_doum(0.24, 78.0), 420), 0, 0.85)
    add_at(fp, fish_mmf if fish_mmf is not None else synth_vocal_formant(145, 95, 0.26, 380, 900), int(SR * 0.04), 0.72)
    export_master_sfx("SFX/Surf/SFX_Surf_FacePlant.wav", fp)

    # 2. Combat (6)
    sl = np.zeros(int(SR * 0.36), dtype=np.float32)
    add_at(sl, synth_doum(0.30, 118.0), 0, 0.85)
    if drum_thump is not None:
        add_at(sl, soft_norm(drum_thump, 0.9), 0, 0.65)
    if ov_drum is not None:
        add_at(sl, ov_drum, 0, 0.25)
    add_at(sl, synth_tek(0.10, 560.0), 0, 0.45)
    export_master_sfx("SFX/Combat/SFX_Combat_Slam.wav", sl)

    t = np.arange(int(SR * 0.11), dtype=np.float32) / SR
    pip = np.sin(2.0 * np.pi * np.cumsum(np.linspace(980, 420, t.shape[0])) / SR) * np.exp(-t * 32.0)
    export_master_sfx("SFX/Combat/SFX_Combat_PipShot.wav", pip)

    t = np.arange(int(SR * 0.30), dtype=np.float32) / SR
    prk = bandpass(RNG.normal(0, 1, t.shape).astype(np.float32), 600, 3800) * np.exp(-t * 18.0)
    prk += np.sin(2.0 * np.pi * np.cumsum(np.linspace(260, 88, t.shape[0])) / SR) * np.exp(-t * 12.0) * 0.8
    export_master_sfx("SFX/Combat/SFX_Combat_PricklerHit.wav", prk)

    st = np.zeros(int(SR * 0.28), dtype=np.float32)
    t = np.arange(st.shape[0], dtype=np.float32) / SR
    st += np.sin(2.0 * np.pi * np.cumsum(np.linspace(480, 980, t.shape[0])) / SR) * np.exp(-t * 12.0) * 0.65
    add_at(st, synth_clap(0.10), int(SR * 0.08), 0.35)
    if ov_clap is not None:
        add_at(st, ov_clap, int(SR * 0.08), 0.25)
    export_master_sfx("SFX/Combat/SFX_Combat_SnatcherSteal.wav", st)

    ss = np.zeros(int(SR * 0.34), dtype=np.float32)
    add_at(ss, synth_doum(0.24, 140.0), 0, 0.72)
    add_at(ss, synth_oud_pluck(74, 0.30), int(SR * 0.04), 0.62)
    export_master_sfx("SFX/Combat/SFX_Combat_SnatcherSlam.wav", ss)

    t = np.arange(int(SR * 0.18), dtype=np.float32) / SR
    slc = highpass(RNG.normal(0, 1, t.shape).astype(np.float32), 1800) * np.exp(-t * 24.0) * 0.6
    slc += np.sin(2.0 * np.pi * np.cumsum(np.linspace(1400, 620, t.shape[0])) / SR) * np.exp(-t * 20.0) * 0.45
    export_master_sfx("SFX/Combat/SFX_Combat_ScarfSlice.wav", slc)

    # 3. Mabel & Boss (7)
    lng = np.zeros(int(SR * 0.60), dtype=np.float32)
    t = np.arange(lng.shape[0], dtype=np.float32) / SR
    add_at(lng, synth_tuba(38, 0.54), 0, 0.75)
    lng += lowpass(RNG.normal(0, 1, t.shape).astype(np.float32), 260) * np.sin(np.pi * t / 0.60) * 0.45
    export_master_sfx("SFX/Mabel/SFX_Mabel_Lunge.wav", lng)

    wr = np.zeros(int(SR * 0.58), dtype=np.float32)
    add_at(wr, synth_tuba(50, 0.35), 0, 0.65)
    add_at(wr, synth_hum(57, 0.44), int(SR * 0.10), 0.72)
    export_master_sfx("SFX/Mabel/SFX_Mabel_WormRideStart.wav", wr)

    bt = np.zeros(int(SR * 0.92), dtype=np.float32)
    crunch = bandpass(RNG.normal(0, 1, int(SR * 0.22)).astype(np.float32), 300, 3200) * np.exp(-np.arange(int(SR * 0.22)) / SR * 16.0)
    add_at(bt, crunch, 0, 0.9)
    add_at(bt, synth_doum(0.28, 72.0), 0, 0.85)
    bleh = fish_bleh if fish_bleh is not None else synth_vocal_formant(240, 130, 0.42, 650, 1750)
    add_at(bt, bleh, int(SR * 0.24), 0.80)
    export_master_sfx("SFX/Mabel/SFX_Mabel_Bite.wav", bt)

    snz = np.zeros(int(SR * 0.65), dtype=np.float32)
    add_at(snz, fish_sneeze if fish_sneeze is not None else synth_vocal_formant(310, 180, 0.34, 720, 2100), 0, 0.78)
    puff = bandpass(RNG.normal(0, 1, int(SR * 0.30)).astype(np.float32), 600, 3800) * np.exp(-np.arange(int(SR * 0.30)) / SR * 12.0)
    add_at(snz, puff, int(SR * 0.12), 0.65)
    export_master_sfx("SFX/Mabel/SFX_Mabel_Sneeze.wav", snz)

    warn = np.zeros(int(SR * 0.45), dtype=np.float32)
    add_at(warn, synth_tuba(45, 0.18), 0, 0.7)
    add_at(warn, synth_tuba(51, 0.22), int(SR * 0.16), 0.75)
    export_master_sfx("SFX/Mabel/SFX_Boss_TollCrabWarn.wav", warn)

    crk = np.zeros(int(SR * 0.40), dtype=np.float32)
    add_at(crk, synth_doum(0.28, 88.0), 0, 0.8)
    if metal_clink is not None:
        add_at(crk, soft_norm(metal_clink, 0.9), 0, 0.65)
    add_at(crk, bandpass(RNG.normal(0, 1, int(SR * 0.22)).astype(np.float32), 900, 4600) * np.exp(-np.arange(int(SR * 0.22)) / SR * 20.0), 0, 0.55)
    export_master_sfx("SFX/Mabel/SFX_Boss_TollCrabCrack.wav", crk)

    dfd = np.zeros(int(SR * 1.45), dtype=np.float32)
    add_at(dfd, synth_tuba(38, 0.55), 0, 0.78)
    if ov_brass is not None:
        add_at(dfd, ov_brass, 0, 0.24)
    add_at(dfd, synth_doum(0.35, 76.0), int(SR * 0.08), 0.82)
    for i, m in enumerate((62, 66, 69, 74)):
        add_at(dfd, synth_oud_pluck(m, 0.65), int(SR * (0.28 + i * 0.16)), 0.62)
    export_master_sfx("SFX/Mabel/SFX_Boss_TollCrabDefeat.wav", dfd)

    # 4. Pickups & World (6)
    dew = np.zeros(int(SR * 0.20), dtype=np.float32)
    if bubble_pop is not None:
        add_at(dew, soft_norm(bubble_pop, 0.9), 0, 0.65)
    t = np.arange(dew.shape[0], dtype=np.float32) / SR
    dew += np.sin(2.0 * np.pi * 1175.0 * t) * np.exp(-t * 24.0) * 0.55
    export_master_sfx("SFX/Pickups/SFX_Pickup_Dew.wav", dew)

    rel = np.zeros(int(SR * 0.58), dtype=np.float32)
    if reward_bell is not None:
        add_at(rel, soft_norm(reward_bell, 0.9), 0, 0.72)
    add_at(rel, synth_oud_pluck(74, 0.52), int(SR * 0.05), 0.45)
    export_master_sfx("SFX/Pickups/SFX_Pickup_Relic.wav", rel)

    kt = np.zeros(int(SR * 0.42), dtype=np.float32)
    for i, m in enumerate((69, 74, 78)):
        add_at(kt, synth_whistle(m, 0.18), int(SR * i * 0.09), 0.55)
    export_master_sfx("SFX/Pickups/SFX_Pickup_Kite.wav", kt)

    gh = np.zeros(int(SR * 1.15), dtype=np.float32)
    add_at(gh, synth_tuba(50, 0.85), 0, 0.52)
    if ov_brass is not None:
        add_at(gh, ov_brass, 0, 0.24)
    add_at(gh, synth_tuba(57, 0.95), int(SR * 0.10), 0.46)
    add_at(gh, synth_whistle(74, 0.78), int(SR * 0.22), 0.42)
    export_master_sfx("SFX/Pickups/SFX_World_GoldenHour.wav", gh)

    oas = np.zeros(int(SR * 0.68), dtype=np.float32)
    for i, m in enumerate((62, 69, 74)):
        add_at(oas, synth_oud_pluck(m, 0.52), int(SR * i * 0.11), 0.62)
    export_master_sfx("SFX/Pickups/SFX_World_Oasis.wav", oas)

    trk = np.zeros(int(SR * 0.50), dtype=np.float32)
    add_at(trk, synth_clap(0.16), 0, 0.55)
    if ov_clap is not None:
        add_at(trk, ov_clap, 0, 0.28)
    add_at(trk, synth_oud_pluck(78, 0.36), int(SR * 0.05), 0.58)
    add_at(trk, synth_oud_pluck(81, 0.38), int(SR * 0.14), 0.58)
    export_master_sfx("SFX/Pickups/SFX_World_Trick.wav", trk)

    # 5. UI (4)
    tap = np.zeros(int(SR * 0.11), dtype=np.float32)
    if ui_pop is not None:
        add_at(tap, soft_norm(ui_pop, 0.85), 0, 0.75)
    else:
        add_at(tap, synth_tek(0.08, 720.0), 0, 0.65)
    export_master_sfx("SFX/UI/SFX_UI_Tap.wav", tap)

    den = np.zeros(int(SR * 0.24), dtype=np.float32)
    add_at(den, synth_tuba(42, 0.11), 0, 0.70)
    add_at(den, synth_tuba(38, 0.13), int(SR * 0.09), 0.70)
    export_master_sfx("SFX/UI/SFX_UI_Denied.wav", den)

    ps = np.zeros(int(SR * 0.18), dtype=np.float32)
    add_at(ps, synth_oud_pluck(62, 0.16), 0, 0.65)
    export_master_sfx("SFX/UI/SFX_UI_Pause.wav", ps)

    res = np.zeros(int(SR * 0.95), dtype=np.float32)
    for i, m in enumerate((62, 66, 69, 74)):
        add_at(res, synth_oud_pluck(m, 0.58), int(SR * i * 0.12), 0.58)
    add_at(res, synth_doum(0.32, 98.0), 0, 0.42)
    export_master_sfx("SFX/UI/SFX_UI_Results.wav", res)


def build_sand_glide_loop():
    """Board on sand: a steady hiss. The game changes its volume and pitch with speed, so it has no swell of its own."""
    n = int(3.0 * SR)
    xf = int(SR * 0.35)
    hiss = bandpass(np.random.default_rng(48).normal(0, 1, n + xf).astype(np.float32), 700, 3800)
    sand = decode_audio(LIB_CLIPS["sand"], 1)
    out = make_seamless_loop(hiss / (np.std(hiss) + 1e-6), 0.35)
    if sand is not None:
        grit = highpass(tile_to_length(sand, n, 0.35), 500)
        out[:min(n, grit.shape[0])] += (grit / (np.std(grit) + 1e-6))[:n] * 0.6
    out = np.tanh(out / np.std(out) * 0.45) * 0.55
    # Any point of a seamless loop can be the start: take the smoothest one.
    local = np.convolve(out, np.ones(16) / 16, mode="valid")
    out = np.roll(out, -int(np.argmin(np.abs(local[16:] - local[:-16]))) - 16)
    write_wav_raw(os.path.join(AUDIO_ROOT, "SFX", "Surf", "SFX_Surf_GlideLoop.wav"), out)


def main():
    print("Building WormWake Phase 6 audio suite (37 assets)...")
    build_adaptive_stems()
    build_boss_and_menu_music()
    build_ambience_loops()
    build_all_sfx()
    build_sand_glide_loop()
    print("Done building all 37 assets under Assets/Audio/.")


if __name__ == "__main__":
    main()
