# Plugin repository standards

How plugins are released through this repository's `repo.json`, the standard every published plugin repo follows, and how to add a new one.

Users install from:

```
https://raw.githubusercontent.com/baanderson40/dalamud_plugins/main/repo.json
```

## How releasing works

```
plugin repo                                   dalamud_plugins (this repo)
───────────                                   ───────────────────────────
bump <Version> in csproj, commit, push
scripts/release.sh <repo-dir> <version>  ──►  (run from here; pushes tag v<version>)
.github/workflows/release.yml
  build + test + check latest.zip
  GitHub release with latest.zip
  repository_dispatch plugin-released ──────►  .github/workflows/update-repo.yml
                                               scripts/build_repo.py
                                                 latest release → manifest json from zip
                                                 + links, DownloadCount, LastUpdate, Changelog
                                               commit repo.json
```

- `plugins.json` lists the published plugins. `build_repo.py` reads it; `release.sh` uses it to find project paths.
- `update-repo.yml` also runs every 12h (to refresh download counts), on manual dispatch, and when `plugins.json` or `build_repo.py` change.
- **Never edit `repo.json` by hand.** The workflow overwrites it. If a plugin fails to build an entry, its previous entry is kept.
- The changelog players see in the Dalamud installer is the GitHub release body, written by the release workflow from commit subjects (see [Commit messages](#commit-messages)). `build_repo.py` drops the `**Full Changelog**` link and any `## New Contributors` section before writing `Changelog`.

### `plugins.json` keys

| Key | Default | Use |
|---|---|---|
| `repo` | required | `owner/name` on GitHub |
| `project` | required | Plugin project folder and csproj name |
| `internalName` | `project` | Manifest json name inside the zip, when AssemblyName differs from the project |
| `asset` | `latest.zip` | Release asset name, when a custom workflow uploads something else |
| `workflow` | `release.yml` | Workflow file `release.sh` watches, when a repo uses a custom one |
| `tagPrefix` | `v` | Tag prefix |
| `downloadCountOffset` | `0` | Downloads from deleted historical releases, added to the count |
| `enabled` | `true` | `false` hides the plugin from `repo.json` without deleting its config |

## Releasing

1. **Pick the version.** Four parts, `major.minor.patch.build`, higher than the last tag:
   - `patch` for fixes, `minor` for features, `major` for breaking changes (config resets, removed features, new required plugins).
   - `build` for a re-release with no code changes (packaging fix, Dalamud SDK rebuild).
2. **Bump `<Version>`** in `<Project>/<Project>.csproj`, commit on `main`, push.
3. **Dry run** from this repo:
   ```bash
   scripts/release.sh ../<Repo> <version> --dry-run
   ```
   It checks: clean tree, on `main`, in sync with origin, csproj version matches, tag is new and higher than the last one.
4. **Release:**
   ```bash
   scripts/release.sh ../<Repo> <version>
   ```
   It pushes tag `v<version>`, watches the release run, then reports one of:
   - `Dispatch sent ...` then `repo.json lists <Plugin> <version>.` Done (usually about 1 minute).
   - `Warning: REPO_DISPATCH_TOKEN is not set ...`: released; `repo.json` updates on the 12h schedule. Fix the secret ([Dispatch token](#dispatch-token)).
   - `Error: dispatch step finished with ...`: released, but the token lacks access or expired.
   - `Warning: repo.json still lists ...`: check the `Update repo.json` run in this repo's Actions.
5. **Optional:** edit the GitHub release notes to reword them. The next `update-repo.yml` run (within 12h) copies the edit into `Changelog`.

Never tag or create releases by hand, and never push all tags (`git push --tags`).

### Checking a release by hand

- In the plugin's Release run, **Notify plugin repository** is ✅ and its log ends with `Dispatch sent to baanderson40/dalamud_plugins`. If the token is missing, the step still passes but the run shows a yellow annotation: `REPO_DISPATCH_TOKEN not set`.
- This repo's Actions show an **Update repo.json** run with event `repository_dispatch`.
- Read `repo.json` through the API; the raw URL is cached for a few minutes:
  ```bash
  gh api repos/baanderson40/dalamud_plugins/contents/repo.json -H 'Accept: application/vnd.github.raw'
  ```

## Standards

Copy files from [`templates/`](templates/) instead of linking to them, and keep plugin-specific content.

### Layout

```
<repo>/
├─ .github/workflows/release.yml   templates/.github/workflows/release.yml
├─ .github/workflows/build.yml     templates/.github/workflows/build.yml
├─ .editorconfig                   templates/.editorconfig
├─ .gitattributes                  templates/.gitattributes
├─ .gitignore                      templates/.gitignore (append repo-specific entries)
├─ <Project>.sln or .slnx          at repo root, with x64 platforms
├─ <Project>/<Project>.csproj      plugin project
├─ <Project>/<Project>.json        Dalamud manifest
├─ <Project>/packages.lock.json
├─ <Project>.Tests/                if tests exist
├─ images/icon.png                 512x512 PNG recommended (min 64x64), supplied by the owner
├─ README.md                       templates/README.md structure
├─ LICENSE.md                      templates/LICENSE.md (AGPL-3.0-or-later)
└─ AGENTS.md                       include templates/AGENTS.release.md section
```

- Default branch `main`. No long-lived `dev` or `testing` branches; release from `main`.
- No tracked build output, IDE user files, or local notes (`bin/`, `obj/`, `.vs/`, `*.user`, `*.DotSettings.user`, `.vscode/`).

### Solution

- At the repo root, containing the plugin project and any test projects.
- Defines `Debug|x64` and `Release|x64` solution platforms (`Any CPU` optional). The plugin maps to `x64`; test projects on plain `net10.0` map to `Any CPU`.
- `dotnet build <sln> -c Release -p:Platform=x64` must succeed. Without an x64 solution platform it fails with an invalid solution configuration error.

### csproj ([`templates/Plugin.csproj`](templates/Plugin.csproj))

- `Dalamud.NET.Sdk/<current>`, `net10.0-windows`, `Platforms=x64`, `AppendTargetFrameworkToOutputPath=false`, `Nullable` and `ImplicitUsings` enabled.
- `<Version>` is **the only** version source, four parts. CI fails if the tag and `<Version>` differ.
- `Authors=baanderson40`, `PackageProjectUrl`, `PackageLicenseExpression=AGPL-3.0-or-later`.
- Copy `images/icon.png` to the output so dev builds show the icon.
- Manifest metadata (Name, Author, Punchline, Tags) goes in `<Project>.json`, not the csproj.
- `packages.lock.json` is committed. CI restores with `--locked-mode`.

### Manifest ([`templates/Plugin.json`](templates/Plugin.json))

- Required: `Author` (`baanderson40`), `Name`, `InternalName` (= AssemblyName), `Punchline`, `Description` (main command and required plugins), `ApplicableVersion: "any"`, `RepoUrl`, `IconUrl` (raw URL on `main`), `Tags`, `AcceptsFeedback`, `FeedbackMessage`.
- Leave out `AssemblyVersion` and `DalamudApiLevel`; DalamudPackager adds them.
- The release workflow rejects a package missing Author, Name, Punchline, Description or RepoUrl.

### Workflows

- Use the template `release.yml` and `build.yml`, setting only `PROJECT`, `ASSEMBLY` and `TEST_COMMAND`.
- Release asset is `latest.zip` (DalamudPackager output). Tags are `v<version>`. No testing channel.
- A repo that needs extra build steps may use a custom workflow (set `workflow` and `asset` in `plugins.json`). It must keep the template's behavior: trigger only on `v*.*.*.*` tags, reject tags not on `main`, check tag = csproj `<Version>`, check the package, copy the template's **Build release notes** step and publish with `body_path: release-notes.md`, and keep a step named exactly **Notify plugin repository** that never skips: it sends the dispatch, or, when the token is empty, emits `::warning::REPO_DISPATCH_TOKEN not set; ...` and succeeds. `release.sh` looks for that step name and warning text.

### Commit messages

Use [Conventional Commits](https://www.conventionalcommits.org/): `type(scope): subject`. The release workflow turns commits since the previous tag into the release notes:

- `feat:` → **New**, `fix:` → **Fixed**. Scope and type are dropped and the first letter is capitalized, so `fix(ui): keep window position on reload` becomes `- Keep window position on reload`.
- Everything else (`chore`, `docs`, `ci`, `build`, `refactor`, `test`, ...) and merge commits are left out.
- No `feat`/`fix` commits: `Maintenance release: no user-facing changes.` First release: `Initial release.`

Write `feat` and `fix` subjects for players: what changed for them, not how. Keep version bumps in a separate `chore:` commit (e.g. `chore: bump version to 1.2.0.0`) so they don't appear in the notes.

### README ([`templates/README.md`](templates/README.md))

Sections: title, icon, punchline, Features, Installation (custom repo URL), Requirements, Usage (commands table), Configuration, Building from source, Support, License. No links to local or private files.

### UI theming ([`UI-THEMING.md`](UI-THEMING.md))

All plugin windows share one look: the same widgets, rounding and spacing, with a dark and a light palette taken from the plugin's icon, plus a Dalamud theme that leaves Dalamud's colours alone. Start from [`templates/ImGuiThemeReference.cs`](templates/ImGuiThemeReference.cs), not another plugin's code. Restyling changes only the look, keeps existing theme ids, and starts with an owner-approved plan (palette, combos that become segments, widgets that change).

### Waivers

The owner can waive a standard item for a repo, typically a fork where matching the baseline would add drift from upstream. Record each waiver and its reason in that repo (README, AGENTS.md, or a comment next to the setting) so later agents don't flag it again.

## Adding a new plugin

1. Repo is public, default branch `main`.
2. Apply the [Standards](#standards): copy the templates, fill in the manifest and csproj, add the solution with x64 platforms, README, LICENSE, AGENTS.md release section.
3. Owner supplies `images/icon.png`.
4. Add the `REPO_DISPATCH_TOKEN` secret to the repo ([Dispatch token](#dispatch-token)).
5. Add the repo to `plugins.json` (and any non-default keys), and add it to this repo's README **Releases** section.
6. Check the done criteria below, then [release](#releasing). First public version is `0.1.0.0` unless the plugin already has a higher one.

### Done criteria

1. `dotnet build <sln> -c Release -p:Platform=x64` succeeds.
2. The Release x64 build produces `<Project>/bin/.../<Assembly>/latest.zip` with `<Assembly>.dll` and `<Assembly>.json` at its root, and that json has every required manifest field.
3. Tests pass, if there are any.
4. `scripts/release.sh <repo-dir> <version> --dry-run` passes.
5. The `REPO_DISPATCH_TOKEN` secret is set.

## Maintenance

### Dispatch token

The plugin workflow's built-in token can only act on its own repo. To notify this repo, it uses `REPO_DISPATCH_TOKEN`, a fine-grained personal access token stored as a secret in each plugin repo.

Create or renew (yearly):

1. GitHub → **Settings → Developer settings → Personal access tokens → Fine-grained tokens → Generate new token** (or **Regenerate** on the existing one).
2. Name `dalamud_plugins dispatch`, expiration 1 year.
3. Repository access: **Only select repositories** → `baanderson40/dalamud_plugins`.
4. Permissions: **Contents → Read and write**; everything else No access.
5. Set it in every repo in `plugins.json`. Run from this repo; the prompt hides input.

   bash (WSL):
   ```bash
   for r in $(python3 -c 'import json; print(" ".join(p["repo"] for p in json.load(open("plugins.json"))["plugins"]))'); do
     gh secret set REPO_DISPATCH_TOKEN -R "$r"
   done
   ```

6. Check: `gh secret list -R <owner/repo>` shows `REPO_DISPATCH_TOKEN`.

Until it's renewed, releases still publish and `repo.json` updates on the 12h schedule.

### Dalamud API or SDK bump

1. In every plugin, update `Dalamud.NET.Sdk/<version>` in each csproj and fix any API breaks.
2. Rebuild, test in game, bump `<Version>` (at least `build`), and release each plugin.
3. `repo.json` picks up the new `DalamudApiLevel` from each zip. Plugins not yet re-released keep their old level and stop loading on the new Dalamud until released.

### Hiding or removing a plugin

- Hide: set `"enabled": false` in `plugins.json`. The entry disappears from `repo.json` on the next run; installed copies stay but stop updating.
- Remove: delete its `plugins.json` entry and move it to **Source only** in the README.

### Forks

- In a fork clone, run `gh repo set-default <owner/fork>`. Otherwise `gh release`/`gh run` target upstream.
- Upstream sync brings in upstream tags. Never `git push --tags`; `release.sh` pushes only the one release tag.

## Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| `release.sh`: `<Version>X</Version>; bump it` | csproj not bumped or not pushed | Bump, commit, push, rerun |
| `release.sh`: `differs from origin/main` | Unpushed or unpulled commits | `git push` or `git pull`, rerun |
| Release run: `Tag ... is not on main` | Tag pushed from another branch | Delete the tag (`git push origin :refs/tags/v<x>`, `git tag -d v<x>`), release from `main` |
| Release run: `<Version> is '...' but tag is '...'` | Tagged by hand with a mismatched version | Delete the tag, fix the csproj, use `release.sh` |
| Release run: `Expected one <Assembly>/latest.zip` | `ASSEMBLY` wrong, or DalamudPackager disabled | Set `ASSEMBLY` to the AssemblyName |
| Release run: `Manifest is missing <field>` | Incomplete `<Project>.json` | Add the field |
| `dotnet build <sln> -p:Platform=x64`: invalid solution configuration | No x64 solution platform | Add `Debug\|x64` and `Release\|x64` to the solution |
| Notify step fails: `Dispatch to ... failed` (401/403/404) | Token expired, wrong repo access, or missing Contents write | [Renew the token](#dispatch-token) |
| Annotation `REPO_DISPATCH_TOKEN not set` | Secret missing in that plugin repo | Set it ([Dispatch token](#dispatch-token)) |
| `repo.json` shows the old version | Raw URL cache, or update still running | Read it through the API; check this repo's Actions |
| `release.sh` shows the wrong repo's runs | Fork clone with `gh` default set to upstream | `gh repo set-default <owner/fork>` |
| Plugin missing from `repo.json` | No published release with the configured asset, or `enabled: false` | Check `asset` in `plugins.json` and the release assets |
