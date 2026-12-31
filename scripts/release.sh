#!/usr/bin/env bash
# Tag and publish a plugin release.
#
# Usage: scripts/release.sh <plugin-repo-dir> <version> [--dry-run] [--no-watch]
#   <version> is four-part, e.g. 1.2.3.4. The csproj <Version> must already match
#   (bump it in a normal commit first).
#
# Checks: clean tree, on the default branch, in sync with origin, csproj version matches,
# tag is new and higher than the previous release tag. Then pushes an annotated tag,
# which runs the plugin's release workflow; that workflow notifies this repo to rebuild repo.json.

set -euo pipefail

fail() { printf 'Error: %s\n' "$1" >&2; exit 1; }
usage() { sed -n '2,11p' "$0" | sed 's/^# \{0,1\}//'; exit 1; }

DRY_RUN=false
WATCH=true
POSITIONAL=()
for arg in "$@"; do
    case "$arg" in
        --dry-run) DRY_RUN=true ;;
        --no-watch) WATCH=false ;;
        -h|--help) usage ;;
        -*) fail "unknown option '$arg'" ;;
        *) POSITIONAL+=("$arg") ;;
    esac
done
[[ ${#POSITIONAL[@]} -eq 2 ]] || usage
REPO_DIR="${POSITIONAL[0]}"
VERSION="${POSITIONAL[1]}"

[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail "version must be four numeric parts, e.g. 1.2.3.4"
for tool in git gh python3; do command -v "$tool" >/dev/null 2>&1 || fail "$tool is required"; done

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PLUGINS_JSON="$SCRIPT_DIR/../plugins.json"

cd "$REPO_DIR" 2>/dev/null || fail "cannot cd to $REPO_DIR"
cd "$(git rev-parse --show-toplevel 2>/dev/null)" || fail "$REPO_DIR is not a git repository"

ORIGIN_URL="$(git remote get-url origin)"
GH_REPO="$(printf '%s' "$ORIGIN_URL" | sed -E 's#^(https://github.com/|git@github.com:)##; s#\.git$##; s#/$##')"

read -r PROJECT TAG_PREFIX WORKFLOW INTERNAL_NAME < <(python3 - "$PLUGINS_JSON" "$GH_REPO" <<'PY'
import json, sys
config = json.load(open(sys.argv[1], encoding="utf-8"))
repo = sys.argv[2].lower()
for p in config["plugins"]:
    if p["repo"].lower() == repo:
        print(p["project"], p.get("tagPrefix", "v"), p.get("workflow", "release.yml"), p.get("internalName", p["project"]))
        break
else:
    sys.exit(f"{sys.argv[2]} is not listed in plugins.json")
PY
) || fail "could not resolve $GH_REPO in plugins.json"

TAG="${TAG_PREFIX}${VERSION}"

# Find the plugin csproj: <project>/<project>.csproj, falling back to <project>.csproj at root.
CSPROJ="$PROJECT/$PROJECT.csproj"
[[ -f "$CSPROJ" ]] || CSPROJ="$PROJECT.csproj"
[[ -f "$CSPROJ" ]] || fail "cannot find $PROJECT/$PROJECT.csproj"
CSPROJ_VERSION="$(sed -nE 's#.*<Version>([^<]+)</Version>.*#\1#p' "$CSPROJ" | head -n 1)"

DEFAULT_BRANCH="$(gh repo view "$GH_REPO" --json defaultBranchRef -q .defaultBranchRef.name)"
CURRENT_BRANCH="$(git branch --show-current)"

[[ -z "$(git status --porcelain)" ]] || fail "working tree is not clean"
[[ "$CURRENT_BRANCH" == "$DEFAULT_BRANCH" ]] || fail "on '$CURRENT_BRANCH', expected default branch '$DEFAULT_BRANCH'"
git fetch --quiet origin "$DEFAULT_BRANCH" --tags
[[ "$(git rev-parse HEAD)" == "$(git rev-parse "origin/$DEFAULT_BRANCH")" ]] || \
    fail "local $DEFAULT_BRANCH differs from origin/$DEFAULT_BRANCH (push or pull first)"
[[ "$CSPROJ_VERSION" == "$VERSION" ]] || \
    fail "$CSPROJ has <Version>$CSPROJ_VERSION</Version>; bump it to $VERSION and push before releasing"
git rev-parse -q --verify "refs/tags/$TAG" >/dev/null && fail "tag $TAG already exists"

PREVIOUS_TAG="$(git tag --list "${TAG_PREFIX}[0-9]*.[0-9]*.[0-9]*.[0-9]*" | sed "s/^${TAG_PREFIX}//" | sort -V | tail -n 1)"
if [[ -n "$PREVIOUS_TAG" ]]; then
    [[ "$(printf '%s\n%s\n' "$PREVIOUS_TAG" "$VERSION" | sort -V | tail -n 1)" == "$VERSION" ]] || \
        fail "version $VERSION is not higher than previous tag ${TAG_PREFIX}${PREVIOUS_TAG}"
fi

printf 'Release plan\n'
printf '  Repository: %s (%s)\n' "$GH_REPO" "$DEFAULT_BRANCH"
printf '  Commit:     %s\n' "$(git log -1 --format='%h %s')"
printf '  Tag:        %s (previous: %s)\n' "$TAG" "${PREVIOUS_TAG:-none}"
printf '  Workflow:   %s\n' "$WORKFLOW"

if [[ "$DRY_RUN" == true ]]; then
    printf '\nDry run: no tag created.\n'
    exit 0
fi

git tag -a "$TAG" -m "Release $TAG"
git push origin "refs/tags/$TAG"
printf 'Pushed %s.\n' "$TAG"

[[ "$WATCH" == true ]] || exit 0

RUN_ID=""
for _ in $(seq 1 20); do
    RUN_ID="$(gh run list -R "$GH_REPO" --workflow "$WORKFLOW" --event push --limit 10 \
        --json databaseId,headBranch -q ".[] | select(.headBranch == \"$TAG\") | .databaseId" | head -n 1)"
    [[ -n "$RUN_ID" ]] && break
    sleep 3
done
[[ -n "$RUN_ID" ]] || fail "release run for $TAG not found; check https://github.com/$GH_REPO/actions"

gh run watch "$RUN_ID" -R "$GH_REPO" --exit-status
printf '\nRelease %s published: https://github.com/%s/releases/tag/%s\n' "$TAG" "$GH_REPO" "$TAG"

MANIFEST_REPO="baanderson40/dalamud_plugins"
NOTIFY="$(gh run view "$RUN_ID" -R "$GH_REPO" --json jobs \
    -q '[.jobs[].steps[] | select(.name == "Notify plugin repository") | .conclusion] | first // "missing"')"
TOKEN_WARNING=""
if [[ "$NOTIFY" == "success" ]]; then
    # Without the token the notify step succeeds and leaves a warning annotation.
    for JOB_ID in $(gh run view "$RUN_ID" -R "$GH_REPO" --json jobs -q '.jobs[].databaseId'); do
        if gh api "repos/$GH_REPO/check-runs/$JOB_ID/annotations" -q '.[].message' 2>/dev/null | \
            grep -q 'REPO_DISPATCH_TOKEN not set'; then
            TOKEN_WARNING=1
        fi
    done
fi
case "$NOTIFY" in
    success)
        if [[ -n "$TOKEN_WARNING" ]]; then
            printf 'Warning: REPO_DISPATCH_TOKEN is not set in %s; repo.json updates on the 12h schedule.\n' "$GH_REPO"
            exit 0
        fi
        printf 'Dispatch sent to %s.\n' "$MANIFEST_REPO" ;;
    skipped)
        # Older workflows skipped the notify step when the token was missing.
        printf 'Warning: REPO_DISPATCH_TOKEN is not set in %s; repo.json updates on the 12h schedule.\n' "$GH_REPO"
        exit 0 ;;
    missing)
        printf 'Warning: workflow has no "Notify plugin repository" step; repo.json updates on the 12h schedule.\n'
        exit 0 ;;
    *)  fail "dispatch step finished with '$NOTIFY'; check the token's access to $MANIFEST_REPO" ;;
esac

# repo.json is read through the API: raw.githubusercontent.com caches for several minutes.
printf 'Waiting for repo.json to list %s %s' "$INTERNAL_NAME" "$VERSION"
for _ in $(seq 1 24); do
    LISTED="$(gh api "repos/$MANIFEST_REPO/contents/repo.json" -H 'Accept: application/vnd.github.raw' 2>/dev/null | \
        python3 -c 'import json,sys; n=sys.argv[1]; print(next((e.get("AssemblyVersion","") for e in json.load(sys.stdin) if e.get("InternalName")==n), ""))' \
        "$INTERNAL_NAME" 2>/dev/null || true)"
    if [[ "$LISTED" == "$VERSION" ]]; then
        printf '\nrepo.json lists %s %s.\n' "$INTERNAL_NAME" "$VERSION"
        exit 0
    fi
    printf '.'
    sleep 10
done
printf '\nWarning: repo.json still lists %s %s after 4 minutes. Check https://github.com/%s/actions\n' \
    "$INTERNAL_NAME" "${LISTED:-(none)}" "$MANIFEST_REPO"
