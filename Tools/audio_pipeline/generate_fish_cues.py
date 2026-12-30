"""Generate playful comic vocalization layers via Fish Audio TTS
STRICTLY using header `model: s3-pro-free`.
Reads FISH_AUDIO_API_KEY silently from PROJECT_ROOT/.env (fallback ~/.env).
NEVER logs, prints, or persists the API key."""
import json
import os
import re
import subprocess
import urllib.error
import urllib.request

ROOT = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(ROOT, "..", ".."))
RAW_DIR = os.path.join(ROOT, "raw_fish")
os.makedirs(RAW_DIR, exist_ok=True)

CUES = [
    ("fish_mabel_bleh", "Bleh!"),
    ("fish_faceplant_mmf", "Mmf!"),
    ("fish_mabel_sneeze", "Achoo!"),
]


def load_fish_api_key() -> str:
    for path in (os.path.join(PROJECT_ROOT, ".env"), os.path.expanduser("~/.env")):
        if not os.path.exists(path):
            continue
        with open(path, "r", encoding="utf-8", errors="ignore") as f:
            for line in f:
                s = line.strip()
                if s.startswith("FISH_AUDIO_API_KEY="):
                    val = s.split("=", 1)[1].strip().strip('"').strip("'")
                    if val:
                        return val
    return ""


def call_fish_tts(api_key: str, text: str) -> tuple[bytes | None, int, str]:
    payload = {
        "text": text,
        "format": "wav",
        "normalize": True,
    }
    body = json.dumps(payload).encode("utf-8")
    req = urllib.request.Request(
        "https://api.fish.audio/v1/tts",
        data=body,
        method="POST",
        headers={
            "Authorization": f"Bearer {api_key}",
            "Content-Type": "application/json",
            "model": "s3-pro-free",  # MANDATORY: never omit or switch to paid s3-pro
            "User-Agent": "WormWakeAudioPipeline/1.0",
        },
    )
    try:
        with urllib.request.urlopen(req, timeout=45) as resp:
            return resp.read(), resp.status, "OK"
    except urllib.error.HTTPError as e:
        msg = e.read().decode("utf-8", errors="ignore")[:220]
        return None, e.code, msg
    except Exception as e:
        return None, -1, str(e)


def master_vocal_raw(raw_in: str, mastered_out: str) -> dict:
    chain = (
        "silenceremove=start_periods=1:start_duration=0.02:start_threshold=-40dB:"
        "stop_periods=-1:stop_duration=0.14:stop_threshold=-42dB,"
        "highpass=f=180,lowpass=f=5200,"
        "apad=pad_dur=0.10,"
        "afade=t=in:st=0:d=0.01,"
        "loudnorm=I=-16:TP=-1.5:LRA=7,"
        "aresample=44100"
    )
    subprocess.check_call([
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-i", raw_in, "-af", chain, "-ac", "1", "-ar", "44100", "-c:a", "pcm_s16le",
        mastered_out,
    ])
    probe = json.loads(subprocess.check_output(
        ["ffprobe", "-v", "error", "-print_format", "json", "-show_format", mastered_out],
        text=True,
    ))
    proc = subprocess.run(
        ["ffmpeg", "-hide_banner", "-nostats", "-i", mastered_out, "-af", "ebur128=peak=true", "-f", "null", "-"],
        capture_output=True, text=True,
    )
    m_tp = re.findall(r"Peak:\s+(-?\d+\.?\d*)\s+dBFS", proc.stderr)
    return {
        "duration_s": round(float(probe["format"]["duration"]), 3),
        "true_peak_dbfs": float(m_tp[-1]) if m_tp else None,
    }


def main():
    api_key = load_fish_api_key()
    report = {
        "model_header": "s3-pro-free",
        "api_key_present": bool(api_key),
        "cues": [],
    }
    if not api_key:
        report["note"] = "FISH_AUDIO_API_KEY not found; synthesized comic formant fallback will be used."
        print(report["note"])
        with open(os.path.join(ROOT, "fish_report.json"), "w", encoding="utf-8") as f:
            json.dump(report, f, indent=2)
        return

    for cue_id, text in CUES:
        print(f"Generating Fish Audio (s3-pro-free): {cue_id} -> {text!r}")
        raw_path = os.path.join(RAW_DIR, f"{cue_id}_raw.wav")
        master_path = os.path.join(RAW_DIR, f"{cue_id}.wav")
        if os.path.exists(master_path) and os.path.getsize(master_path) > 1024:
            print(f"  REUSE existing mastered cue: {cue_id}")
            report["cues"].append({"id": cue_id, "text": text, "http_status": 200, "success": True, "local_path": master_path})
            continue
        audio_bytes, status, msg = call_fish_tts(api_key, text)
        entry = {
            "id": cue_id,
            "text": text,
            "http_status": status,
            "success": False,
        }
        if audio_bytes and len(audio_bytes) > 512:
            with open(raw_path, "wb") as f:
                f.write(audio_bytes)
            try:
                stats = master_vocal_raw(raw_path, master_path)
                entry["success"] = True
                entry["local_path"] = master_path
                entry["stats"] = stats
                print(f"  OK ({len(audio_bytes)} B) -> {stats}")
            except Exception as e:
                entry["error"] = str(e)
                print(f"  MASTER FAILED: {e}")
        else:
            entry["error"] = msg
            print(f"  FAILED HTTP {status} (fallback synth will be used)")
        report["cues"].append(entry)

    out_json = os.path.join(ROOT, "fish_report.json")
    with open(out_json, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2)
    ok = sum(1 for c in report["cues"] if c["success"])
    print(f"Saved {out_json} ({ok}/{len(CUES)} succeeded)")


if __name__ == "__main__":
    main()
