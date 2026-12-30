# Plugin repository standards

Standards for plugins published through this repository's `repo.json`, how a release works, and what each plugin repo still needs.

Plugin repo agents: do the checklist for your repo in [Gaps per repository](#gaps-per-repository), using the files in [`templates/`](templates/). Copy templates, don't link to them. Keep plugin-specific content.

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

- Users add `https://raw.githubusercontent.com/baanderson40/dalamud_plugins/main/repo.json`.
- `plugins.json` lists the published plugins. Add a repo there to publish it. Set `"enabled": false` to hide one.
- `update-repo.yml` also runs every 12h (to refresh download counts), on manual dispatch, and when `plugins.json` changes.
- **No manual `repo.json` edits.** The workflow overwrites them.
- Dispatch needs the `REPO_DISPATCH_TOKEN` secret in each plugin repo. See [Dispatch token setup](#dispatch-token-setup). Without it, releases still publish, and `repo.json` catches up on the next scheduled run (up to 12h later).

### Checking a release

`scripts/release.sh` checks the result itself. After the release run, it reports:

- `Dispatch sent to baanderson40/dalamud_plugins.` Then it waits up to 4 minutes for `repo.json` to list the new version, usually about 1 minute.
- `Warning: REPO_DISPATCH_TOKEN is not set ...` when the notify step was skipped. `repo.json` updates on the 12h schedule.
- An error when the notify step failed, usually a token without access to `dalamud_plugins` or an expired token.

Checking by hand:

- In the plugin's Release run, **Notify plugin repository** should be ✅. The **Warn: dispatch token missing** step (named `Dispatch skipped` in older copies) is *supposed* to be skipped. Skipped means the token was present.
- `dalamud_plugins` Actions should show an **Update repo.json** run with event `repository_dispatch`.
- Read `repo.json` through GitHub (`gh api repos/baanderson40/dalamud_plugins/contents/repo.json -H 'Accept: application/vnd.github.raw'`). The `raw.githubusercontent.com` URL is cached for a few minutes and can show the old version.

### Dispatch token setup

A plugin repo's built-in workflow token can only act on that repo. To tell `dalamud_plugins` "a release just happened", the plugin workflow needs a token that is allowed to act on `dalamud_plugins`. That token is a fine-grained personal access token (PAT), stored as a secret in each plugin repo. It is never printed in logs.

One-time setup (owner):

1. GitHub → **Settings → Developer settings → Personal access tokens → Fine-grained tokens → Generate new token**.
2. Name: `dalamud_plugins dispatch`. Expiration: 1 year (set a reminder to renew it).
3. Repository access: **Only select repositories** → `baanderson40/dalamud_plugins`.
4. Repository permissions: **Contents → Read and write**. Leave everything else at No access.
5. Generate it and copy the token.
6. Add it to each published plugin repo. The secret prompt hides input:

   ```bash
   for r in Aetherial-Eviction GatherBuddyEvolved PlotWatch Retainer-Repricer Tradesies Waitingway; do
     gh secret set REPO_DISPATCH_TOKEN -R baanderson40/$r
   done
   ```

   Or paste it into each repo under **Settings → Secrets and variables → Actions → New repository secret**.

When the token expires, repeat steps 1–6. Until then, dispatch steps skip with a warning and the 12h schedule still updates `repo.json`.

## Standards

### Layout

```
<repo>/
├─ .github/workflows/release.yml   templates/.github/workflows/release.yml
├─ .github/workflows/build.yml     templates/.github/workflows/build.yml (recommended)
├─ .editorconfig                   templates/.editorconfig
├─ .gitattributes                  templates/.gitattributes
├─ .gitignore                      templates/.gitignore (append repo-specific entries)
├─ <Project>.sln or .slnx          at repo root, with x64 platforms (see Solution)
├─ <Project>/<Project>.csproj      plugin project
├─ <Project>/<Project>.json        Dalamud manifest
├─ <Project>/packages.lock.json
├─ <Project>.Tests/                if tests exist
├─ images/icon.png                 512x512 PNG recommended (min 64x64)
├─ README.md                       templates/README.md structure
├─ LICENSE.md                      templates/LICENSE.md (AGPL-3.0-or-later)
└─ AGENTS.md                       include templates/AGENTS.release.md section
```

### Solution

- The solution file is at the repo root and includes the plugin project and any test projects.
- It defines `Debug|x64` and `Release|x64` solution platforms. `Any CPU` is optional; x64-only solutions (GBE, Repricer) are fine. The plugin project maps to `x64` for every solution platform. Test projects that target plain `net10.0` map to `Any CPU`.
- Both `dotnet build <sln> -c Release -p:Platform=x64` and `dotnet build <sln> -c Release` must succeed. Without an x64 solution platform, the first one fails with an invalid solution configuration error. See `Waitingway.sln` for a working example.

### csproj ([`templates/Plugin.csproj`](templates/Plugin.csproj))

- `Dalamud.NET.Sdk/15.0.0`, `net10.0-windows`, `Platforms=x64`, `AppendTargetFrameworkToOutputPath=false`, `Nullable` and `ImplicitUsings` enabled.
- `<Version>` is **the only** version source. Use four parts. CI fails if the tag and `<Version>` differ.
- `Authors=baanderson40`, `PackageProjectUrl`, `PackageLicenseExpression=AGPL-3.0-or-later`.
- Copy `images/icon.png` to the output so dev builds show the icon.
- Don't put manifest metadata (Name, Author, Punchline, Tags) in the csproj. Put it in `<Project>.json`.
- `packages.lock.json` is committed. CI restores with `--locked-mode`.
- **Forks:** a fork may waive csproj baseline items that would add differences from upstream and make upstream merges harder. Only the owner can grant a waiver. Record each one, with its reason, in that repo's checklist under **Waivers**, so later agents don't flag it again.

### Manifest ([`templates/Plugin.json`](templates/Plugin.json))

- Required: `Author` (`baanderson40`), `Name`, `InternalName` (= AssemblyName), `Punchline`, `Description` (mentions the main command and required plugins), `ApplicableVersion: "any"`, `RepoUrl`, `IconUrl` (raw URL on the default branch), `Tags`, `AcceptsFeedback`, `FeedbackMessage`.
- Leave `AssemblyVersion` and `DalamudApiLevel` out. DalamudPackager adds them.
- The release workflow rejects a package missing Author, Name, Punchline, Description or RepoUrl.

### Versioning and tags

- Tag `v<major>.<minor>.<patch>.<build>`, e.g. `v1.2.3.4`, on the default branch only. The workflow checks this.
- First public release: `0.1.0.0` unless the plugin already has a higher version.
- Use `scripts/release.sh` (from this repo) instead of tagging by hand. It checks for a clean tree, the default branch, sync with origin, a csproj version match, and a version higher than the last tag.
- Release asset: `latest.zip` (the DalamudPackager output). GBE is the exception, listed in `plugins.json`.
- No testing channel.

### README ([`templates/README.md`](templates/README.md))

Sections: title, icon, punchline, Features, Installation (custom repo URL), Requirements, Usage (commands table), Configuration, Building from source, Support, License. No links to local or private files.

### Default branch

Every repo uses `main` as its default branch. No long-lived `dev` or `testing` branches; release from `main`.

Renaming `master` to `main` (per repo):

```bash
gh api -X POST repos/baanderson40/<repo>/branches/master/rename -f new_name=main
git branch -m master main
git fetch origin
git branch -u origin/main main
git remote set-head origin -a
```

Then update any `master` references: raw `IconUrl`s, README links, workflow branch filters, and AGENTS.md. GitHub redirects web links to a renamed branch, but don't rely on that for `raw.githubusercontent.com` URLs. Check open PRs, which GitHub retargets automatically.

## Gaps per repository

Status: ✅ meets standard · ⚠️ partial · ❌ missing. The table is the initial audit; the checklists below track progress. All six are released. GatherBuddyEvolved has one open item (root `manifest.json`).

| | Aetherial Eviction | GatherBuddyEvolved | PlotWatch | Retainer Repricer | Tradesies | Waitingway |
|---|---|---|---|---|---|---|
| Default branch | ❌ master | ✅ main | ✅ main | ❌ master (+dev, testing) | ✅ main | ✅ main |
| Clean tree | ❌ 3 modified | ✅ | ✅ | ✅ | ✅ | ✅ |
| Solution at root | ❌ slnx in project folder | ✅ | ❌ none | ✅ | ❌ none | ✅ |
| Project in subfolder | ✅ | ✅ | ✅ | ✅ | ❌ at root | ✅ |
| csproj baseline | ⚠️ `0.0.0.1`, `windows7.0`, no icon content | ⚠️ version only from tag | ⚠️ metadata in csproj, "PlotWatch contributors" | ⚠️ `windows7.0` | ❌ minimal, `0.0.0.1` | ⚠️ no URL or license |
| Manifest json | ⚠️ no IconUrl or InternalName | ✅ (+ stale root `manifest.json`) | ❌ missing | ⚠️ no InternalName | ❌ Author "Blake", missing fields | ⚠️ missing RepoUrl, Icon, Feedback |
| Icon | ❌ | ✅ | ❌ | ✅ | ✅ (wrong path in csproj after move) | ❌ |
| README | ❌ | ✅ (check install section) | ❌ (has `PlotWatch-Plan.md`) | ✅ (update install section) | ❌ stub, links a local plan file | ⚠️ short |
| LICENSE | ✅ | ✅ Apache-2.0 (upstream, keep) | ✅ | ✅ | ❌ | ✅ |
| AGENTS.md | ✅ | ✅ | ✅ | ✅ | ❌ | ✅ |
| .editorconfig / .gitattributes / .gitignore | ⚠️ / ✅ / ⚠️ | ✅ / ❌ / ⚠️ | ❌ / ❌ / ⚠️ | ✅ / ✅ / ⚠️ | ❌ / ❌ / ⚠️ | ❌ / ❌ / ⚠️ |
| Tests | none | ✅ | `PlotWatch.Tests` | none | `Tradesies.Tests` | `Waitingway.Tests` (`dotnet run`) |
| Release workflow | ❌ | ⚠️ custom, tags `*.*.*.*` | ❌ | ⚠️ zips whole `bin` folder | ❌ | ❌ |
| GitHub releases | none | none (gh default repo points upstream) | none | none (old releases deleted) | none | none |
| Other | – | `.vscode/settings.json`, `*.DotSettings.user` tracked | – | `bin/release.sh`, `bin/post-release.sh` obsolete | – | – |

### Aetherial Eviction (`baanderson40/Aetherial-Eviction`) ✅ released v0.1.0.0

- [x] Commit the 3 uncommitted files (`AutoLoginService.cs`, `ConfigWindow.cs`, `Plugin.cs`) as the startup auto-login feature, before any standardization changes. Build first.
- [x] Rename the default branch `master` to `main` (see [Default branch](#default-branch)).
- [x] Move `AetherialEviction/AetherialEviction.slnx` to the repo root and fix its project path. Keep its x64 platform; check `dotnet build AetherialEviction.slnx -c Release -p:Platform=x64`.
- [x] csproj: apply the baseline. Set `<Version>0.1.0.0</Version>` and `net10.0-windows` (check that `windows7.0` isn't needed for the P/Invoke). Add `AppendTargetFrameworkToOutputPath=false`, `Authors` and the icon content. Keep `AllowUnsafeBlocks` and ECommons.
- [x] Manifest: add `InternalName` and `IconUrl` (branch `main`).
- [x] Add `images/icon.png`. **Owner supplies.**
- [x] Add `README.md` from the template. Commands, background-render bypasses, auto-login option.
- [x] Add `.editorconfig`. Replace `.gitignore` with the template.
- [x] Add `release.yml` (`PROJECT=AetherialEviction`, `ASSEMBLY=AetherialEviction`, `TEST_COMMAND=""`) and `build.yml`.
- [x] AGENTS.md: update the build paths after the slnx move ("No CI workflow exists" will no longer be true). Add the release section.
- [x] Released `v0.1.0.0`; listed in `repo.json`; dispatch confirmed.

### GatherBuddyEvolved (`baanderson40/GatherBuddyEvolved`, fork of GatherBuddyReborn) ✅ released v7.5.0.0

- [x] Run `gh repo set-default baanderson40/GatherBuddyEvolved`. The current default is upstream, so `gh release`/`gh run` hit the wrong repo.
- [x] `publish.yaml`: change the trigger from `'*.*.*.*'` to `'v*.*.*.*'`. Upstream sync brings tags like `7.5.8.37` into the local repo, and any `git push --tags` would currently publish them. Strip the `v` when deriving the version.
- [x] `publish.yaml`: add the tag-on-default-branch check, the csproj `<Version>` check, and the "Notify plugin repository" dispatch step from the template. Keep the Raphael/Rust steps and the `GatherBuddyEvolved.zip` asset name (configured in `plugins.json`).
- [x] csproj: make `<Version>` the release version source (currently `7.5.0.0`; CI overrides it from the tag). Bump before each release.
- [ ] Root `manifest.json` duplicates `GatherBuddy/GatherBuddyEvolved.json` and is out of date ("requires vnavmesh"). **Owner decision pending.** A deletion of `manifest.json` and its `GatherBuddy.sln` Solution Items entry is staged locally but not committed (seen 2026-12-30); commit it only once the owner confirms. Report anything that reads it (workflows, scripts, docs, the upstream sync) so the owner can decide.
- [x] Untrack `GatherBuddy.sln.DotSettings.user` and `.vscode/settings.json`, and add them to `.gitignore`.
- [x] Add `.gitattributes` (check line-ending churn against upstream before adopting `eol=lf`; skip if it would rewrite upstream files).
- [x] README: add an Installation section with the custom repo URL. Keep the Apache-2.0 license.
- [x] ~~AGENTS.md: add the release section~~ Waived (see below).
- [x] Released `v7.5.0.0` (asset `GatherBuddyEvolved.zip`); listed in `repo.json`; dispatch confirmed.

**csproj baseline (owner decisions):**

- [x] `Nullable`: met. `Dalamud.NET.Sdk` 15.0.0 enables it in its `Sdk.props`, and GBE inherits it. No csproj change needed.

**Waivers** (granted by the owner; don't flag again):

- `ImplicitUsings` stays off. All source files already list their usings, so turning it on gains nothing, could cause name clashes with GBE types, and adds a difference from upstream. New files must include their own `using` lines (e.g. `using System.Linq;`).
- `AGENTS.md` stays local and ignored by git (`/AGENTS.md` in `.gitignore`) because it contains private details. Release instructions for agents come from this file instead.
- Target framework stays `net10.0-windows10.0.26100.0`, from commit `5c58516b`, to match upstream. Switching to `net10.0-windows` would be cosmetic.

### PlotWatch (`baanderson40/PlotWatch`) ✅ released v0.1.0.0

- [x] Create `PlotWatch/PlotWatch.json` from the template. Move Name, Author, Punchline, Description and Tags out of the csproj. Set Author to `baanderson40`.
- [x] csproj: apply the baseline. Keep the BuildId metadata and message targets. Add the icon content.
- [x] Add `images/icon.png`. **Owner supplies.**
- [x] Add `PlotWatch.sln` at the root with `PlotWatch` and `PlotWatch.Tests`, with x64 solution platforms (see [Solution](#solution)).
- [x] Replace `PlotWatch-Plan.md` with `README.md` from the template. Move the plan to `docs/` or delete it if it isn't meant to be public.
- [x] Add `.editorconfig` and `.gitattributes`, and align `.gitignore`.
- [x] Add `release.yml` (`PROJECT=PlotWatch`, `ASSEMBLY=PlotWatch`, `TEST_COMMAND` for `PlotWatch.Tests`) and `build.yml`.
- [x] AGENTS.md: add the release section.
- [x] Released `v0.1.0.0`; listed in `repo.json`; dispatch confirmed.
- [x] Rename the workflow step `Dispatch skipped` to `Warn: dispatch token missing`.

### Retainer Repricer (`baanderson40/Retainer-Repricer`) ✅ released v1.4.0.1

- [x] Rename the default branch `master` to `main` (see [Default branch](#default-branch)). Update the `IconUrl` in `RetainerRepricer.json` and any README image links from `master` to `main`.
- [x] Replace `.github/workflows/release.yml` with the template (`PROJECT=RetainerRepricer`, `ASSEMBLY=RetainerRepricer`). The current one zips all of `bin/Release/win-x64/*` instead of the packager zip and doesn't check the version.
- [x] Delete `bin/release.sh` and `bin/post-release.sh` (replaced by the central `scripts/release.sh` and `update-repo.yml`). Then remove the `!/bin/...` exceptions from `.gitignore` and use the template.
- [x] Drop the dev/testing branch flow. First check that `dev` and `testing` have no commits missing from the default branch (`git log main..origin/dev`, `git log main..origin/testing`). If they do, report them and don't delete anything. Otherwise delete both branches locally and on GitHub. Remove dev/testing mentions from README, AGENTS.md, issue templates and workflow triggers.
- [x] csproj: `net10.0-windows` (check that `windows7.0` isn't required), add `AppendTargetFrameworkToOutputPath=false`, `Authors` and the baseline props. Keep the AutoRetainerAPI submodule reference.
- [x] Manifest: add `InternalName` (`RetainerRepricer`).
- [x] README: Installation section with the custom repo URL.
- [x] AGENTS.md: replace the old release-script instructions with the release section.
- [x] Next release must be higher than `1.4.0.0`. That version was previously published; its release was deleted, and the 178 historical downloads are kept via `downloadCountOffset`.
- [x] Released `v1.4.0.1`; listed in `repo.json` with 178 historical downloads; dispatch confirmed.
- [ ] Optional: delete the ignored local leftovers `bin/latest-tag-downloads.sh`, `bin/release-prompt.txt` and the `bin/` folder (never tracked).

### Tradesies (`baanderson40/Tradesies`) ✅ released v0.1.0.0

- [x] Restructure: move the plugin into `Tradesies/` (`Tradesies/Tradesies.csproj`, sources, `Tradesies.json`, `packages.lock.json`). Keep `Tradesies.Tests/`, `docs/` and `images/` at the root. Add `Tradesies.sln` with x64 solution platforms (see [Solution](#solution)). Drop the `Compile Remove="Tradesies.Tests\**"` workaround.
- [x] csproj: apply the baseline (`<Version>0.1.0.0</Version>`, icon `..\images\icon.png`).
- [x] Manifest: Author `baanderson40`. Add `ApplicableVersion`, `RepoUrl`, `IconUrl` (branch `main`), `AcceptsFeedback` and `FeedbackMessage`.
- [x] Add `LICENSE.md`: copy `templates/LICENSE.md` (AGPL-3.0-or-later, same as the other repos). Set `PackageLicenseExpression` to `AGPL-3.0-or-later` in the csproj.
- [x] Rewrite `README.md` from the template. Remove the reference to `~/.opencode/plan/trade-plugin.md`. Keep the requirements (MappingTheRealm, Lifestream, AutoRetainer) and the `navprobe` command.
- [x] Add `AGENTS.md` (build, architecture, release section), `.editorconfig` and `.gitattributes`, and align `.gitignore`.
- [x] Add `release.yml` (`PROJECT=Tradesies`, `ASSEMBLY=Tradesies`, `TEST_COMMAND` for `Tradesies.Tests`) and `build.yml`.
- [x] Released `v0.1.0.0`; listed in `repo.json`; dispatch confirmed.

### Waitingway (`baanderson40/Waitingway`) ✅ released v0.1.0.0

- [x] Manifest: add `InternalName`, `RepoUrl`, `IconUrl` (branch `main`), `AcceptsFeedback` and `FeedbackMessage`.
- [x] Add the csproj icon content and `IconUrl`. **The owner supplies `images/icon.png`**; don't create a placeholder.
- [x] csproj: add `PackageProjectUrl` and `PackageLicenseExpression`.
- [x] Expand `README.md` to the template structure (installation, commands, AutoRetainer requirement).
- [x] Add `.editorconfig` and `.gitattributes`, and align `.gitignore`.
- [x] Add `release.yml` (`PROJECT=Waitingway`, `ASSEMBLY=Waitingway`, `TEST_COMMAND="dotnet run --project Waitingway.Tests/Waitingway.Tests.csproj -c Release"`) and `build.yml`.
- [x] AGENTS.md: add the release section.
- [x] Add `Debug|x64` / `Release|x64` solution platforms to `Waitingway.sln` (`5b895a7`).
- [x] Released `v0.1.0.0`; listed in `repo.json`; dispatch confirmed.
- [x] Rename the workflow step `Dispatch skipped` to `Warn: dispatch token missing`.

### dalamud_plugins (this repo)

- [x] Rename the default branch `master` to `main`. The `repo.json` URL, README and `update-repo.yml` already use `main`.
- [x] Commit and push the release tooling (`plugins.json`, `scripts/`, `templates/`, `.github/workflows/update-repo.yml`, `repo.json`, README, this file).
- [x] Run `update-repo.yml` manually once to confirm it works. It writes `[]` until the first plugin release.

## Done criteria (per repo)

1. All checklist items are done or explicitly waived by the owner.
2. `dotnet build <sln> -c Release -p:Platform=x64` succeeds.
3. A local Release x64 build produces `<Project>/bin/.../<Assembly>/latest.zip` containing `<Assembly>.dll` and `<Assembly>.json`, and that json has every required manifest field.
4. Tests pass, if there are any.
5. `scripts/release.sh <repo-dir> <version> --dry-run` passes from this repo.
6. `REPO_DISPATCH_TOKEN` secret is set (done for all six repos).

## Owner decisions

| # | Decision | Repo | Status |
|---|---|---|---|
| 1 | Uncommitted auto-login work | Aetherial Eviction | ✅ Commit it |
| 2 | Icons | AE, PlotWatch, Waitingway | ✅ Owner supplies `images/icon.png` (all three done); agents wire up csproj and `IconUrl` |
| 3 | dev/testing branch flow | Retainer Repricer | ✅ Drop it; release from `main` (done) |
| 4 | Root `manifest.json` | GatherBuddyEvolved | ⏳ Owner reviewing; agent leaves it and reports its usages |
| 5 | Tradesies license | Tradesies | ✅ AGPL-3.0-or-later, same as the other repos (done) |
| 6 | Default branch name | AE, Repricer, `dalamud_plugins` | ✅ Rename `master` to `main` everywhere (all done) |
| 7 | `REPO_DISPATCH_TOKEN` PAT | all | ✅ Set in all six repos; confirmed working by the Waitingway release |
