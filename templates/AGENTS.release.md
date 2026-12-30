## Release

- Releases are published through the central repo `baanderson40/dalamud_plugins`; see its `STANDARDS.md`.
- `<Version>` in `PROJECT/PROJECT.csproj` is the only version source. Four parts: `major.minor.patch.build`.
- To release: bump `<Version>` in a commit on the default branch, push, then from the central repo run
  `scripts/release.sh <this-repo-dir> <version>`. It pushes tag `v<version>`.
- `.github/workflows/release.yml` builds, checks `latest.zip`, publishes the GitHub release, and notifies
  the central repo, which regenerates `repo.json`.
- Do not create tags, releases, or edit `repo.json` by hand.
- Manifest metadata lives in `PROJECT/PROJECT.json`; DalamudPackager adds AssemblyVersion and DalamudApiLevel.
