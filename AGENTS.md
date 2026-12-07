# Assignment Desk project instructions

Put Windows application source and icons under `src/`, installer and updater files under `installer/`, and GitHub release helpers under `scripts/`. Keep `Build.ps1` and `Build-Installer.ps1` at the repository root. Keep the bundled workflow in `Workflow.txt`.

## Releases

- Every push to `main` must build the portable EXE and installer directly from the pushed commit, then publish both and the SHA-256 manifest to GitHub Releases. Keep this in [.github/workflows/windows-release.yml](.github/workflows/windows-release.yml). Routine updates require one push.
- Let the workflow assign the version from `src/AssemblyVersion.cs` and the GitHub Actions run number. Update the baseline only when starting a new version series. Preserve prior releases and keep the installer asset name `AssignmentDesk-Setup.exe` stable.
- Leave the existing installer AppId unchanged. Preserve the Windows user's presets, preferences, and any workflow override when updating. Keep the per-user Windows updater registered through Setup and verify its version and checksum checks when changing packaging.
- Keep the historical EXEs in `Versions/`. Generated installers belong under `Installers/` locally and under GitHub Releases for published updates. Keep local scratch files, mockups, and duplicate portable builds out of Git.

## Checks before committing

Build the app and package Setup when changing source, the bundled workflow, packaging, or update behavior. Verify that the installer version matches its portable EXE, the SHA-256 manifest matches both assets, and release or update changes preserve the user's install settings. Use a separate output folder for local checks so existing packages remain available.
