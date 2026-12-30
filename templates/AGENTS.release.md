## Release

- Releases go through the central repo `baanderson40/dalamud_plugins`. Follow its `STANDARDS.md` → **Releasing**.
- `<Version>` in `PROJECT/PROJECT.csproj` is the only version source. Four parts: `major.minor.patch.build`.
- To release: bump `<Version>` in a commit on `main`, push, then from the central repo run
  `scripts/release.sh <this-repo-dir> <version> --dry-run`, then without `--dry-run`. It pushes tag `v<version>`.
- `.github/workflows/release.yml` builds, checks `latest.zip`, publishes the GitHub release, and notifies
  the central repo, which regenerates `repo.json`.
- Done when `release.sh` reports `repo.json lists <Plugin> <version>.` Report any warning or error it prints.
- Never create tags or releases by hand, push all tags, or edit `repo.json`.
- Manifest metadata lives in `PROJECT/PROJECT.json`; DalamudPackager adds AssemblyVersion and DalamudApiLevel.
