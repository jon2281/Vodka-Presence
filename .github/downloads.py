"""Build SVG counters from the downloads of the actual release ZIPs."""
import json
import os
from pathlib import Path
import re
from urllib.request import Request, urlopen

repo = os.environ["GITHUB_REPOSITORY"]
if repo != "jon2281/Vodka-Presence":
    raise SystemExit("Set the project in downloads.py before using a fork")
headers = {"Accept": "application/vnd.github+json", "User-Agent": "release-download-counts"}
if os.getenv("GH_TOKEN"):
    headers["Authorization"] = "Bearer " + os.environ["GH_TOKEN"]


def release(ref):
    url = f"https://api.github.com/repos/{repo}/releases/{ref}"
    with urlopen(Request(url, headers=headers), timeout=30) as response:
        return json.load(response)


windows = re.compile(r"Vodka-Presence-[0-9]+(?:\.[0-9]+)+(?:-[a-zA-Z0-9.]+)*-Windows-x64\.zip")


def inventory(get, current_release):
    if not current_release or current_release.get("prerelease") or current_release.get("draft"):
        raise ValueError("No published stable release")
    files = [a for a in current_release["assets"] if windows.fullmatch(a["name"]) and a.get("state") == "uploaded"]
    if len(files) != 1:
        raise ValueError("Current ZIP has not finished publication")
    latest = files[0]["id"]
    current_count = files[0]["download_count"]
    if type(latest) is not int or type(current_count) is not int or current_count < 0:
        raise ValueError("Invalid latest ZIP")
    seen = {}
    for page in range(1, 51):
        items = get(page)
        if not isinstance(items, list):
            raise ValueError("Missing release data")
        for rel in items:
            if rel.get("draft"):
                continue
            for asset in rel["assets"]:
                if asset["state"] != "uploaded" or not windows.fullmatch(asset["name"]):
                    continue
                count = asset["download_count"]
                aid = asset["id"]
                if type(count) is not int or count < 0 or type(aid) is not int:
                    raise ValueError("Invalid asset data")
                seen[aid] = max(seen.get(aid, 0), count)
        if len(items) < 100:
            break
    else:
        raise ValueError("Incomplete release list")
    if latest not in seen:
        raise ValueError("Latest release has not propagated to the release list")
    # A new download can land between GET /latest and GET /releases.
    seen[latest] = max(seen[latest], current_count)
    return seen[latest], sum(seen.values())


def overview(now, total):
    if type(now) is not int or type(total) is not int or now < 0 or total < now:
        raise ValueError("Invalid count pair")
    a, b = f"{now:,}", f"{total:,}"
    t = f"GitHub Windows ZIPs, {b} across all versions including previews, {a} on the latest stable release"
    first = 57 + 8 * len(b)
    second = 56 + 8 * len(a)
    w = 21 + first + second
    return f"""<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="23" role="img" aria-label="{t}">
  <title>{t}</title>
  <rect width="{w}" height="23" fill="#20293d" rx="5"/>
  <path d="M{21+first} 0H{w-5}q5 0 5 5v13q0 5-5 5H{21+first}Z" fill="#5cead4"/>
  <path d="M13 5v8m-3-3 3 3 3-3m-8 4v2h10v-2" fill="none" stroke="#5cead4" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round"/>
  <g font-family="Verdana,DejaVu Sans,sans-serif" font-size="11" text-anchor="middle">
    <text x="{21+first/2:g}" y="15.5" fill="#f5f7fc">{b} total</text>
    <text x="{21+first+second/2:g}" y="15.5" fill="#11182a" font-weight="700">{a} latest</text>
  </g>
</svg>
"""


def badge(filename, item, match, color):
    # The checksum and GitHub-generated source archives are deliberately excluded.
    assets = [a for a in item["assets"] if re.fullmatch(match, a["name"]) and a["state"] == "uploaded"]
    if len(assets) != 1:
        raise ValueError(f"Expected one matching ZIP for {filename}")
    value = int(assets[0]["download_count"])
    label = f"{value:,}"
    unit = "download" if value == 1 else "downloads"
    size = max(32, len(label) * 8 + 16)
    w = 93 + size
    svg = f"""<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="22" role="img" aria-label="{label} {unit}">
  <title>{label} {unit}</title>
  <rect width="{w}" height="22" rx="5" fill="#20293d"/>
  <path d="M93 0H{w-5}q5 0 5 5v12q0 5-5 5H93Z" fill="{color}"/>
  <path d="M13 5v8m-3-3 3 3 3-3m-8 4v2h10v-2" stroke="{color}" stroke-width="1.35" stroke-linecap="round" stroke-linejoin="round" fill="none"/>
  <g font-family="Verdana,DejaVu Sans,sans-serif" font-size="11" text-anchor="middle">
    <text x="55" y="15" fill="#f5f7fc">{unit}</text>
    <text x="{93+size/2:g}" y="15" font-weight="700" fill="#11182a">{label}</text>
  </g>
</svg>
"""
    Path("counts", filename).write_text(svg, encoding="utf-8", newline="\n")
    print(assets[0]["name"], value)


Path("counts").mkdir(exist_ok=True)
# Read all releases from the canonical Windows release repository. An error
# must leave the last published images intact. No fallback to an old preview.
current = release("latest")


def listing(page):
    url = f"https://api.github.com/repos/{repo}/releases?per_page=100&page={page}"
    with urlopen(Request(url, headers=headers), timeout=30) as response:
        return json.load(response)


now, total = inventory(listing, current)
for item in current["assets"]:
    if windows.fullmatch(item["name"]) and item["state"] == "uploaded":
        item["download_count"] = now
badge("windows.svg", current, windows.pattern, "#5cead4")
Path("counts/overview.svg").write_text(overview(now, total), encoding="utf-8", newline="\n")
print("Windows ZIPs across releases and previews", total)
