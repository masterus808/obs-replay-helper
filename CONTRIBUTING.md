# Contributing

Fork the project, create a branch, and open a pull request against `main`. Describe the behavior you changed and any compatibility limits. Keep personal profiles, paths, recordings and logs out of commits.

The runnable helper lives in `src/`. Use `Setup.vbs` for the optional Windows wizard. OBS loads `replay-notify.lua` directly; keep the other runtime files beside it. Use a disposable recording folder for testing. A successful save moves the file. See [image credits](docs/credits.md) for documentation assets.

## Packaging

Run `python scripts/package.py` using Python 3.10 or later. No packages are required. The script creates and verifies `dist/OBS-Replay-Helper.zip` and writes `dist/notes.md`. For a second build, pass a fresh output directory, for example `python scripts/package.py dist/second`.

The package has an explicit file list. Add new runtime files to it. Keep the upstream sound license and notice with the WAV.

## Releases

Once the repository is public, a push to `main` that changes `VERSION` runs **Release**. Maintainers can push a new `MAJOR.MINOR.PATCH` number directly or merge a contribution. The workflow builds the ZIP, calculates its SHA-256, and publishes a GitHub release for that commit. Other pushes leave releases alone.

For a failed run, inspect the tag and release first. If neither exists, choose **Actions → Release → Run workflow → main**. Existing tags and releases are never replaced. If a partial release exists, resolve it before retrying or use a new version.

Only the release job receives write access. Pull request checks use a read-only token. Automatic jobs skip private repositories. Before publication, a maintainer can explicitly enable private runner minutes on **Run workflow** for a single release from `main`. The release job uses a standard Linux runner with a two-minute timeout.
