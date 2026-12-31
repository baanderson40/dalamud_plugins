#!/usr/bin/env python3
"""Regenerate repo.json from the latest GitHub release of each plugin in plugins.json.

For every plugin the script:
  1. lists the repository's published (non-draft, non-prerelease) releases,
  2. downloads the configured asset from the newest release that has it,
  3. reads the DalamudPackager manifest json inside the zip,
  4. adds download links, DownloadCount, LastUpdate and Changelog.

If a plugin fails (network, missing manifest, ...) its previous repo.json entry is kept.
Plugins without any release are skipped.

Usage: build_repo.py [--root DIR]
Environment: GITHUB_TOKEN or GH_TOKEN (optional, raises the API rate limit).
"""

from __future__ import annotations

import argparse
import io
import json
import os
import re
import sys
import urllib.error
import urllib.request
import zipfile
from datetime import datetime
from pathlib import Path

API = "https://api.github.com"
USER_AGENT = "dalamud-repo-builder"
VERSION_RE = re.compile(r"^\d+\.\d+\.\d+\.\d+$")
CHANGELOG_LIMIT = 4000


class NoRelease(Exception):
    pass


def warn(message: str) -> None:
    if os.environ.get("GITHUB_ACTIONS") == "true":
        print(f"::warning::{message}")
    else:
        print(f"warning: {message}", file=sys.stderr)


def http_get(url: str, api: bool) -> bytes:
    headers = {"User-Agent": USER_AGENT}
    if api:
        headers["Accept"] = "application/vnd.github+json"
        headers["X-GitHub-Api-Version"] = "2022-11-28"
        token = os.environ.get("GITHUB_TOKEN") or os.environ.get("GH_TOKEN")
        if token:
            headers["Authorization"] = f"Bearer {token}"
    request = urllib.request.Request(url, headers=headers)
    with urllib.request.urlopen(request, timeout=60) as response:
        return response.read()


def list_releases(repo: str) -> list[dict]:
    releases: list[dict] = []
    for page in range(1, 11):
        data = json.loads(http_get(f"{API}/repos/{repo}/releases?per_page=100&page={page}", api=True))
        if not data:
            break
        releases.extend(data)
        if len(data) < 100:
            break
    return [r for r in releases if not r.get("draft") and not r.get("prerelease")]


def find_asset(release: dict, name: str) -> dict | None:
    return next((a for a in release.get("assets", []) if a.get("name") == name), None)


def read_manifest(zip_bytes: bytes, internal_name: str) -> dict:
    with zipfile.ZipFile(io.BytesIO(zip_bytes)) as archive:
        names = archive.namelist()
        preferred = f"{internal_name}.json"
        if preferred in names:
            return json.loads(archive.read(preferred).decode("utf-8-sig"))
        candidates = []
        for name in names:
            if "/" in name or not name.endswith(".json") or name.endswith(".deps.json"):
                continue
            try:
                data = json.loads(archive.read(name).decode("utf-8-sig"))
            except ValueError:
                continue
            if isinstance(data, dict) and "AssemblyVersion" in data and "InternalName" in data:
                candidates.append(data)
        if len(candidates) != 1:
            raise ValueError(f"expected one plugin manifest at zip root, found {len(candidates)} (looked for {preferred})")
        return candidates[0]


def clean_changelog(body: str) -> str:
    """Release body as shown in the Dalamud installer: drop GitHub-only parts.

    Removes the "**Full Changelog**: <link>" line and any "## New Contributors" section
    from auto-generated notes. The release page keeps them.
    """
    lines = []
    skipping = False
    for line in body.replace("\r\n", "\n").split("\n"):
        stripped = line.strip()
        if stripped.startswith("## "):
            skipping = stripped.lower() == "## new contributors"
        if skipping or stripped.startswith("**Full Changelog**"):
            continue
        lines.append(line)
    return "\n".join(lines).strip()


def epoch(timestamp: str) -> int:
    return int(datetime.fromisoformat(timestamp.replace("Z", "+00:00")).timestamp())


def build_entry(plugin: dict, previous: dict | None) -> dict:
    repo = plugin["repo"]
    asset_name = plugin.get("asset", "latest.zip")
    tag_prefix = plugin.get("tagPrefix", "v")
    internal_name = plugin.get("internalName", plugin["project"])

    releases = list_releases(repo)
    with_asset = [r for r in releases if find_asset(r, asset_name)]
    if not with_asset:
        raise NoRelease(f"{repo}: no published release has asset {asset_name}")
    with_asset.sort(key=lambda r: r.get("published_at") or r.get("created_at"), reverse=True)
    latest = with_asset[0]
    asset = find_asset(latest, asset_name)

    # browser_download_url is fetched without auth: the CDN redirect rejects forwarded tokens.
    manifest = read_manifest(http_get(asset["browser_download_url"], api=False), internal_name)

    version = str(manifest.get("AssemblyVersion", ""))
    if not VERSION_RE.match(version):
        raise ValueError(f"{repo}: manifest AssemblyVersion '{version}' is not a four-part version")
    tag = latest["tag_name"]
    if tag != f"{tag_prefix}{version}":
        warn(f"{repo}: tag {tag} does not match AssemblyVersion {version}")

    downloads = sum(
        a.get("download_count", 0)
        for r in releases
        for a in r.get("assets", [])
        if a.get("name") == asset_name
    ) + int(plugin.get("downloadCountOffset", 0))
    if previous:
        downloads = max(downloads, int(previous.get("DownloadCount", 0)))

    url = asset["browser_download_url"]
    entry = dict(manifest)
    entry.setdefault("RepoUrl", f"https://github.com/{repo}")
    entry["IsHide"] = False
    entry["IsTestingExclusive"] = False
    entry["DownloadLinkInstall"] = url
    entry["DownloadLinkUpdate"] = url
    entry["DownloadLinkTesting"] = url
    entry["DownloadCount"] = downloads
    entry["LastUpdate"] = epoch(latest.get("published_at") or latest["created_at"])
    body = clean_changelog(latest.get("body") or "")
    if body:
        entry["Changelog"] = body[:CHANGELOG_LIMIT]
    else:
        entry.pop("Changelog", None)
    return entry


def repo_key(url: str) -> str:
    return url.lower().removesuffix(".git").rstrip("/").removeprefix("https://github.com/")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parent.parent)
    args = parser.parse_args()

    config = json.loads((args.root / "plugins.json").read_text(encoding="utf-8"))
    repo_json = args.root / "repo.json"
    previous_entries = json.loads(repo_json.read_text(encoding="utf-8")) if repo_json.exists() else []
    previous_by_repo = {repo_key(e.get("RepoUrl", "")): e for e in previous_entries}

    entries = []
    failures = 0
    for plugin in config["plugins"]:
        if not plugin.get("enabled", True):
            continue
        previous = previous_by_repo.get(plugin["repo"].lower())
        try:
            entry = build_entry(plugin, previous)
            print(f"{plugin['repo']}: {entry['InternalName']} {entry['AssemblyVersion']} ({entry['DownloadCount']} downloads)")
            entries.append(entry)
        except NoRelease as error:
            print(f"skip: {error}")
        except (urllib.error.URLError, ValueError, KeyError, zipfile.BadZipFile) as error:
            failures += 1
            warn(f"{plugin['repo']}: {error}")
            if previous:
                warn(f"{plugin['repo']}: keeping previous entry {previous.get('AssemblyVersion')}")
                entries.append(previous)

    entries.sort(key=lambda e: e.get("Name", "").lower())
    repo_json.write_text(json.dumps(entries, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    print(f"wrote {repo_json} with {len(entries)} plugin(s), {failures} failure(s)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
