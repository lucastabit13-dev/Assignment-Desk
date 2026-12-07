# Assignment Desk

Assignment Desk is a Windows app for preparing an assignment and its instructions, previewing the prompt, and handing it off to Codex. You can save reusable presets, run written-answer assignments in the app, or continue in Codex desktop when a task needs Computer Use or manual humanizing.

## Install on Windows

1. Get `AssignmentDesk-Setup-v<version>.exe` from **Releases** on GitHub or from the local `Installers\v<version>` folder after building it.
2. Run Setup and open **Assignment Desk** from the Windows Start menu. Setup also offers an optional desktop shortcut.
3. For a new version, close Assignment Desk and run the newer installer over the existing installation. The installer updates the app in place. Updates are installed when you run Setup.

The installer supports Windows 10 and Windows 11 with [.NET Framework 4.8 or later](https://learn.microsoft.com/dotnet/framework/install/on-windows-and-server). It installs for the current Windows user by default under `%LOCALAPPDATA%\Programs\Assignment Desk`. To remove the app, open **Settings → Apps → Installed apps** and choose **Uninstall** for Assignment Desk.

For portable use, run the EXE from the [version archive](Versions/README.md) or download the portable asset under Releases. The setup and portable downloads are unsigned. Each release package includes SHA-256 hashes you can compare with `Get-FileHash` in PowerShell.

## Run an assignment

- Choose written answers and keep Codex's draft to run through the Codex CLI in Assignment Desk. Paste the prompt or questions, provide a link, or select local files. For a site that requires sign-in, paste the relevant text or attach the material.
- **Computer Use** and **Manual humanizing** run in the ChatGPT desktop app's Codex chat. Assignment Desk prepares the prompt. Review it and press Send in Codex. If the composer is blank, paste the prepared prompt. For work in your existing browser tabs, enable the Chrome integration and select `@Chrome` in Codex. Enable `@Computer` for desktop app control when needed.
- In **Writing options**, choose **Humanize manually**. Codex writes all textbox text to one batch that Assignment Desk loads in the **Humanizing panel**. Paste the humanized batch into the panel, then use **Copy for Codex** and send it in the same chat. If Codex cannot write the file, copy its draft block and use **Import copied draft**.
- Both writing options direct Codex to check the final wording with ZeroGPT in your already-open Chrome window using the Chrome integration. For written answers with manual humanizing off, choose **Open Codex desktop** from the run screen to use that integration. If the check cannot run, Codex reports it as unavailable and continues without a manual handoff.
- With Computer Use enabled, **Autosubmit** appears on **Run & review**. It starts off for each assignment. Turn it on to have Codex submit the completed assignment after checking that it is saved. The toggle resets if you change the assignment or writing options.

You can preview the prompt before a run. For in-app results, copy the answer or follow up in the same Codex session. For desktop runs, review results and follow up in that chat. The assignment prompt instructs Codex to leave work unsubmitted unless you request submission.

## Reuse a setup with presets

Open **Presets** from the sidebar or press **Ctrl+Shift+P**. Select **New preset**, name it, choose a work mode and writing mode, and add any reusable instructions. Use **Save as preset** on the Writing options screen to start with the current settings.

Select a saved preset and choose **Use preset** to apply it. If you already added an assignment, Assignment Desk takes you to **Run & review**. Otherwise, it takes you to **Assignment**. Applying a preset keeps the current assignment text and attachments, replaces the writing instructions, and resets Autosubmit to off. Edit a saved preset and choose **Save changes** to rename or update it.

Presets are stored for your Windows user in `%LOCALAPPDATA%\AssignmentDesk\presets.json`.

Use **Animations** in the sidebar to turn the opening animation and page turns on or off in Assignment Desk. Press **Esc** to skip an animation in progress.

The installed and portable editions share the same presets and animation setting. Both live outside the installation folder and survive an update or uninstall.

## Codex setup

Assignment Desk bundles the repository's [Workflow.txt](Workflow.txt) in the EXE. To customize the installed or portable app, place an edited copy named `Workflow.txt` next to its EXE. The app reads that copy when it creates a new prompt. **Preview prompt** shows the exact instructions. Remove or rename the override to use the bundled workflow again. Setup preserves the override if you created one. A follow-up in an existing CLI session sends only the follow-up message.

Use the ChatGPT desktop app for desktop handoff. For in-app runs, use Codex CLI with an existing sign-in. If Assignment Desk cannot find a compatible CLI, install it with `npm install -g @openai/codex`, then run `codex login` and reopen Assignment Desk. This route requires Node.js and npm. For a CLI installed in a custom location, set `CODEX_CLI_PATH` to the absolute path of its `codex.exe` before launching Assignment Desk. You can also use the desktop handoff for written answers.

- [Codex CLI documentation](https://learn.chatgpt.com/docs/non-interactive-mode)
- [Chrome extension setup](https://learn.chatgpt.com/docs/chrome-extension)
- [Computer Use setup](https://learn.chatgpt.com/docs/computer-use)

## Build from source

Open PowerShell in this folder and run `.\Build.ps1`. The Windows .NET Framework compiler builds a portable EXE with the icon and workflow embedded. The script archives it as `Versions\v<version>\AssignmentDesk.exe` using the version in [Program.cs](Program.cs). Each archive has its own executable and remains available when you release a newer one.

For a test build, pass an explicit output path.

```powershell
.\Build.ps1 -Output (Join-Path $env:TEMP 'AssignmentDesk-test.exe')
```

To build Setup locally, install [Inno Setup 6](https://jrsoftware.org/inno-setup/downloads) for the compiler, then run:

```powershell
.\Build-Installer.ps1
```

The script packages the archived EXE for the current source version and writes Setup, a versioned portable EXE, and `SHA256SUMS.txt` to `Installers\v<version>`. Use `-CompilerPath` for a custom location of `ISCC.exe`, `-Version v1.4.1` to package a specific archive, or `-OutputDirectory` to build a separate copy of a package that already exists.

## Publish this folder to GitHub

In GitHub Desktop, select **File → Add local repository** and choose this Assignment Desk folder. Use **Publish repository** to choose the repository name and visibility. The [GitHub Desktop publishing guide](https://docs.github.com/en/desktop/adding-and-cloning-repositories/adding-an-existing-project-to-github-using-github-desktop) shows the same steps.

The source, installer definition, release workflow, and **Versions** archive are included. The root portable copies, generated installers, and local test files are ignored by Git. Installer downloads go on the GitHub release.

For the first installer release, create and push the tag `v1.4.1` on the commit that contains the release files. In GitHub Desktop, right-click the commit under **History**, choose **Create Tag**, and push. The [Windows release workflow](.github/workflows/windows-release.yml) packages the release and attaches all three files to a draft under **Releases**. Open the draft, review the notes and assets, and publish it. [GitHub Desktop tag instructions](https://docs.github.com/en/desktop/managing-commits/managing-tags-in-github-desktop).

## Update the installer for a future release

1. Make the app changes and update both version attributes in [Program.cs](Program.cs). For example, use `1.4.2.0` for release tag `v1.4.2`.
2. Run `.\Build.ps1` and test the new archived EXE. Run `.\Build-Installer.ps1` if you want a local installer to test over the previous installation.
3. Add the new version to the [archive index](Versions/README.md). Commit and push the changes, including the new numbered folder under **Versions**. Create and push the matching tag on that commit.
4. Review and publish the draft once the **Windows release** action succeeds. Users install the new version by downloading and running its Setup EXE.

Keep the `AppId` in [the installer definition](installer/AssignmentDesk.iss) stable so future installers update the existing Windows installation. If you only need the new installer locally, the first two steps are enough.

## Project files

| File or folder | Purpose |
| --- | --- |
| [MainForm.cs](MainForm.cs), [PaperControls.cs](PaperControls.cs), [Program.cs](Program.cs) | Windows interface, animations, and application entry point |
| [PresetDialog.cs](PresetDialog.cs), [PresetStore.cs](PresetStore.cs) | Preset editing and per-user storage |
| [CodexBackend.cs](CodexBackend.cs), [Workflow.txt](Workflow.txt) | Prompt preparation, CLI sessions, and desktop handoff |
| [Build.ps1](Build.ps1), [Build-Installer.ps1](Build-Installer.ps1) | Portable EXE and installer packaging |
| [Versions](Versions/README.md) | Historical portable builds |
