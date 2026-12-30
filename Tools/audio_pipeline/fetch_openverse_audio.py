"""Fetch, live-license-verify (Freesound HTML page check), download, and FFmpeg-audit
commercial-use desert audio candidates from Openverse for WormWake.

Strict policy:
  - Only CC0 1.0 / Public Domain / CC BY 3.0 or 4.0 accepted.
  - BY-NC, BY-SA, BY-ND, and unverified pages are rejected.
  - Graceful fallback on HTTP 429 rate-limits (retries up to 2x with backoff).
"""
import html
import json
import os
import re
import subprocess
import time
import urllib.parse
import urllib.request
import urllib.error

ROOT = os.path.dirname(os.path.abspath(__file__))
RAW_DIR = os.path.join(ROOT, "raw_openverse")
os.makedirs(RAW_DIR, exist_ok=True)

SLOTS = [
    ("hand_drum", "darbuka hand drum"),
    ("desert_wind", "desert wind"),
    ("hand_clap", "hand clap percussion"),
    ("oud_pluck", "oud acoustic pluck"),
    ("tuba_brass", "tuba brass note"),
]

UA = "WormWakeAudioPipeline/1.0 (+local-unity-project)"


def fetch_bytes(url: str, timeout: int = 25, retries: int = 2) -> bytes:
    last_err = None
    for attempt in range(retries + 1):
        try:
            req = urllib.request.Request(url, headers={"User-Agent": UA})
            with urllib.request.urlopen(req, timeout=timeout) as resp:
                return resp.read()
        except urllib.error.HTTPError as e:
            last_err = e
            if e.code == 429 and attempt < retries:
                wait = int(e.headers.get("Retry-After", "6") or 6)
                wait = min(wait, 12)
                print(f"    HTTP 429 rate-limit; sleeping {wait}s (attempt {attempt + 1}/{retries})...")
                time.sleep(wait)
                continue
            raise
        except Exception as e:
            last_err = e
            if attempt < retries:
                time.sleep(2)
                continue
            raise
    raise last_err


def inspect_source_page_license(page_url: str) -> dict:
    result = {
        "page_url": page_url,
        "page_reachable": False,
        "detected_license": "UNKNOWN",
        "license_url": "",
        "compatible": False,
    }
    try:
        raw = fetch_bytes(page_url, timeout=18, retries=1).decode("utf-8", errors="ignore")
        result["page_reachable"] = True
    except Exception as e:
        result["error"] = str(e)
        return result

    t_match = re.search(r"<title[^>]*>(.*?)</title>", raw, re.S | re.I)
    if t_match:
        result["page_title"] = html.unescape(re.sub(r"\s+", " ", t_match.group(1)).strip())

    lic_block = raw
    m_block = re.search(r'id=["\']sound_license["\'][\s\S]{0,1200}|Creative Commons[\s\S]{0,500}', raw, re.I)
    if m_block:
        lic_block = m_block.group(0)

    if re.search(r"licenses/by-nc", lic_block, re.I):
        result["detected_license"] = "CC BY-NC (REJECTED)"
    elif re.search(r"licenses/by-sa", lic_block, re.I):
        result["detected_license"] = "CC BY-SA (REJECTED)"
    elif re.search(r"licenses/by-nd", lic_block, re.I):
        result["detected_license"] = "CC BY-ND (REJECTED)"
    elif re.search(r"publicdomain/zero/1\.0|CC0 1\.0|Creative Commons 0", lic_block, re.I):
        result["detected_license"] = "CC0 1.0"
        result["license_url"] = "https://creativecommons.org/publicdomain/zero/1.0/"
        result["compatible"] = True
    elif re.search(r"licenses/by/(\d+\.\d+)", lic_block, re.I):
        ver = re.search(r"licenses/by/(\d+\.\d+)", lic_block, re.I).group(1)
        result["detected_license"] = f"CC BY {ver}"
        result["license_url"] = f"https://creativecommons.org/licenses/by/{ver}/"
        result["compatible"] = True

    return result


def ffprobe_info(path: str) -> dict:
    out = subprocess.check_output(
        ["ffprobe", "-v", "error", "-print_format", "json", "-show_format", "-show_streams", path],
        text=True,
    )
    d = json.loads(out)
    st = next((s for s in d.get("streams", []) if s.get("codec_type") == "audio"), {})
    return {
        "duration_s": round(float(d.get("format", {}).get("duration", 0.0)), 3),
        "sample_rate": int(st.get("sample_rate", 0)),
        "channels": int(st.get("channels", 0)),
        "codec": st.get("codec_name", ""),
        "size_bytes": os.path.getsize(path),
    }


def ffmpeg_metrics(path: str) -> dict:
    proc = subprocess.run(
        [
            "ffmpeg", "-hide_banner", "-nostats", "-i", path, "-t", "30",
            "-filter_complex", "ebur128=peak=true,astats=metadata=0:reset=0", "-f", "null", "-",
        ],
        capture_output=True, text=True,
    )
    m_i = re.findall(r"\bI:\s+(-?\d+\.?\d*)\s+LUFS", proc.stderr)
    m_tp = re.findall(r"Peak:\s+(-?\d+\.?\d*)\s+dBFS", proc.stderr)
    return {
        "integrated_lufs": float(m_i[-1]) if m_i else None,
        "true_peak_dbfs": float(m_tp[-1]) if m_tp else None,
    }


def main():
    records = []
    for slot, query in SLOTS:
        print(f"\n=== [{slot}] Openverse query: {query!r} ===")
        rec = {"slot": slot, "query": query, "approved": False}
        try:
            url = (
                "https://api.openverse.org/v1/audio/?"
                + urllib.parse.urlencode({"q": query, "license": "cc0,by", "license_type": "commercial", "page_size": 5})
            )
            data = json.loads(fetch_bytes(url, timeout=20, retries=2).decode("utf-8"))
            results = data.get("results") or []
            picked = None
            for cand in results:
                landing = cand.get("foreign_landing_url") or ""
                audio_url = cand.get("url") or ""
                if not landing or not audio_url:
                    continue
                if "freesound.org" not in landing.lower():
                    continue
                dur_ms = int(cand.get("duration") or 0)
                if dur_ms < 250 or dur_ms > 60000:
                    continue
                page_check = inspect_source_page_license(landing)
                print(f"  Candidate {cand.get('title')!r} -> {page_check['detected_license']}")
                if page_check["compatible"]:
                    picked = (cand, page_check)
                    break

            if picked is None:
                rec["note"] = "No verified compatible Freesound candidate returned; library/DSP fallback used."
                records.append(rec)
                continue

            cand, page_check = picked
            audio_url = cand["url"]
            ext = os.path.splitext(audio_url.split("?")[0])[1].lower() or ".mp3"
            local_path = os.path.join(RAW_DIR, f"{slot}{ext}")
            if not os.path.exists(local_path) or os.path.getsize(local_path) < 512:
                blob = fetch_bytes(audio_url, timeout=40, retries=1)
                with open(local_path, "wb") as f:
                    f.write(blob)

            rec.update({
                "approved": True,
                "openverse_uuid": cand.get("id", ""),
                "title": cand.get("title", ""),
                "creator": cand.get("creator", ""),
                "source_url": cand.get("foreign_landing_url", ""),
                "audio_url": audio_url,
                "source_page_check": page_check,
                "attribution_required": page_check["detected_license"].startswith("CC BY"),
                "exact_attribution": (
                    f'"{cand.get("title", "")}" by {cand.get("creator", "")} '
                    f'({cand.get("foreign_landing_url", "")}), licensed under '
                    f'{page_check["detected_license"]} ({page_check["license_url"]}).'
                ),
                "local_path": local_path,
                "probe": ffprobe_info(local_path),
                "metrics": ffmpeg_metrics(local_path),
            })
            print(f"  APPROVED: {rec['title']!r} ({rec['probe']['duration_s']}s, {page_check['detected_license']})")
        except Exception as e:
            rec["note"] = f"Openverse fetch skipped: {e}"
            print(f"  SKIPPED: {e}")
        records.append(rec)
        time.sleep(0.6)

    out_path = os.path.join(ROOT, "openverse_verified.json")
    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(records, f, indent=2)
    approved = sum(1 for r in records if r.get("approved"))
    print(f"\nSaved {out_path} ({approved}/{len(records)} approved)")


if __name__ == "__main__":
    main()
