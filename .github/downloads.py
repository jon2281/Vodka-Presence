"""Build SVG counters from the downloads of the actual release ZIPs."""
import json
import os
from pathlib import Path
import re
from urllib.request import Request, urlopen

repo = os.environ["GITHUB_REPOSITORY"]
if repo not in ("jon2281/Vodka-Presence", "jon2281/Vice-Air-Radio"):
    raise SystemExit("Set the project in downloads.py before using a fork")
radio = repo.endswith("/Vice-Air-Radio")
headers = {"Accept": "application/vnd.github+json", "User-Agent": "release-download-counts"}
if os.getenv("GH_TOKEN"):
    headers["Authorization"] = "Bearer " + os.environ["GH_TOKEN"]


def release(ref):
    url = f"https://api.github.com/repos/{repo}/releases/{ref}"
    with urlopen(Request(url, headers=headers), timeout=30) as response:
        return json.load(response)


def badge(filename, item, match, color):
    # The checksum and GitHub-generated source archives are deliberately excluded.
    assets = [a for a in item["assets"] if re.fullmatch(match, a["name"]) and a["state"] == "uploaded"]
    if len(assets) != 1:
        raise ValueError(f"Expected one matching ZIP for {filename}")
    value = int(assets[0]["download_count"])
    label = f"{value:,}"
    size = max(32, len(label) * 8 + 16)
    w = 93 + size
    svg = f"""<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="22" role="img" aria-label="{label} downloads">
  <title>{label} downloads</title>
  <rect width="{w}" height="22" rx="5" fill="#20293d"/>
  <path d="M93 0H{w-5}q5 0 5 5v12q0 5-5 5H93Z" fill="{color}"/>
  <path d="M13 5v8m-3-3 3 3 3-3m-8 4v2h10v-2" stroke="{color}" stroke-width="1.35" stroke-linecap="round" stroke-linejoin="round" fill="none"/>
  <g font-family="Verdana,DejaVu Sans,sans-serif" font-size="11" text-anchor="middle">
    <text x="55" y="15" fill="#f5f7fc">downloads</text>
    <text x="{93+size/2:g}" y="15" font-weight="700" fill="#11182a">{label}</text>
  </g>
</svg>
"""
    Path("counts", filename).write_text(svg, encoding="utf-8", newline="\n")
    print(assets[0]["name"], value)


Path("counts").mkdir(exist_ok=True)
prefix = r"Vice-Air-(?:Radio-)?R?" if radio else r"Vodka-Presence-"
badge("windows.svg", release("latest"), prefix + r"[0-9.]+-Windows-x64\.zip", "#5cead4")
if radio:
    badge("news.svg", release("tags/r5-preview1"), r"Vice-Air-News-R5\.zip", "#5cead4")
    badge("fennec.svg", release("tags/r5.2-preview1"), r"Vice-Air-Fennec-Original\.zip", "#ff94b6")
