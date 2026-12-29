# Assignment Desk

Assignment Desk is a Windows app for preparing an assignment and its instructions, previewing the prompt, and handing it off to Codex. You can save reusable presets, run written-answer assignments in the app, or continue in Codex desktop when a task needs Computer Use or manual humanizing.

## Install on Windows

1. Get `AssignmentDesk-Setup.exe` from the latest release's **Assets** on GitHub. Local builds use a versioned setup filename under `Installers\v<version>`.
2. Run Setup and open **Assignment Desk** from the Windows Start menu. Setup also offers an optional desktop shortcut.
3. Leave **Automatically install Assignment Desk updates** enabled in Setup. Windows checks for a newer release at sign-in and every 30 minutes while you are signed in. It installs the update in place once Assignment Desk is closed. Running a newer Setup manually works too.

The installer supports Windows 10 and Windows 11 with [.NET Framework 4.8 or later](https://learn.microsoft.com/dotnet/framework/install/on-windows-and-server). It installs for the current Windows user by default under `%LOCALAPPDATA%\Programs\Assignment Desk`. To remove the app, open **Settings → Apps → Installed apps** and choose **Uninstall** for Assignment Desk.

For portable use, run the EXE from the [version archive](Versions/README.md) or download the portable asset under Releases. The setup and portable downloads are unsigned. Each release package includes SHA-256 hashes you can compare with `Get-FileHash` in PowerShell.

GitHub's Setup includes its own repository as the update source. Public releases need no sign-in for updates. For a private repository, install the [GitHub CLI](https://cli.github.com/) on the Windows PC and sign in with `gh auth login` once. The updater uses that sign-in. The last check is recorded in `%LOCALAPPDATA%\AssignmentDesk\update-status.txt`.

## Run an assignment

- Choose written answers and keep Codex's draft to run through the Codex CLI in Assignment Desk. Paste the prompt or questions, provide a link, or select local files. For a site that requires sign-in, paste the relevant text or attach the material.
- **Computer Use** and **Manual humanizing** run in the ChatGPT desktop app's Codex chat. Assignment Desk prepares the prompt. Review it and press Send in Codex. If the composer is blank, paste the prepared prompt. For work in your existing browser tabs, enable the Chrome integration and select `@Chrome` in Codex. Enable `@Computer` for desktop app control when needed.
- In **Writing options**, choose **Humanize manually**. Codex writes all textbox text to one batch that Assignment Desk loads in the **Humanizing panel**. Paste the humanized batch into the panel, then use **Copy for Codex** and send it in the same chat. If Codex cannot write the file, copy its draft block and use **Import copied draft**.
- Both writing options direct Codex to check the final wording with ZeroGPT in your already-open Chrome window using the Chrome integration. For written answers with manual humanizing off, choose **Open Codex desktop** from the run screen to use that integration. If the check cannot run, Codex reports it as unavailable and continues without a manual handoff.
- **Humanize manually** checks the final wording with ZeroGPT in your already-open Chrome window after you return the batch. If the check is unavailable, Codex continues with delivery. **Keep draft** skips ZeroGPT.
- With Computer Use enabled, **Autosubmit** appears on **Run & review**. It starts off for each assignment. Turn it on to have Codex submit the completed assignment after checking that it is saved. The toggle resets if you change the assignment or writing options.

You can preview the prompt before a run. For in-app results, copy the answer or follow up in the same Codex session. For desktop runs, review results and follow up in that chat. The assignment prompt instructs Codex to leave work unsubmitted unless you request submission.

### Use the prepared prompt with another agent

To hand off to Claude Code, T3 Code, Orca, or another agent host, open **Preview prompt**, choose **Copy prompt**, paste it into a new chat or session in the host you want, and send it. The copied prompt includes the assignment text, special instructions, run settings, and workflow. Assignment Desk only copies local file paths, not file contents, so attach or upload any listed files in that host before asking it to work. Give the host access to the assignment page or app yourself if Computer Use is enabled; the setting does not grant another host browser or desktop access.

The portable handoff uses only the destination host's tools that are actually available. For example, use the normal chat composer in Claude Code, T3 Code, or Orca and paste the prompt there; browser or desktop actions depend on that host's own enabled tools. The `@Chrome` direction and ZeroGPT check are Codex-specific. If another host does not provide that integration, have it report the check as unavailable and continue without inventing a score.

When **Humanize manually** is enabled, the other agent should return the complete numbered draft as one copyable block and wait. In Assignment Desk, open the **Humanizing panel**, use **Import copied draft** if needed, humanize the text, then use **Copy for Codex** to get the numbered batch. Paste that batch back into the same agent session with a request to continue from step 3. The agent should verify that every field is present before entering answers or submitting. For a host without Computer Use, answers are returned in chat for you to place manually.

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

The Windows .NET Framework compiler builds the portable EXE with the icon and workflow embedded. For local testing, specify a build output path. GitHub uses the same build script with its automatically assigned version.

For a test build, pass an explicit output path.

```powershell
.\Build.ps1 -Output (Join-Path $env:TEMP 'AssignmentDesk-test.exe')
```

To build Setup locally, install Inno Setup 6 for the compiler, then package that EXE. [Inno Setup downloads](https://jrsoftware.org/inno-setup/downloads).

```powershell
.\Build-Installer.ps1 -PortablePath (Join-Path $env:TEMP 'AssignmentDesk-test.exe') -OutputDirectory (Join-Path $env:TEMP 'AssignmentDesk-packages')
```

Without `-PortablePath`, the packaging script uses the matching historical EXE under `Versions/`. `-Version v1.4.1` selects a specific archive. Use `-CompilerPath` for a custom location of `ISCC.exe`, `-UpdateRepository owner/repo` to connect a local installer to GitHub, and a fresh `-OutputDirectory` to rebuild a package.

## Publish this folder to GitHub

In GitHub Desktop, select **File → Add local repository** and choose this Assignment Desk folder. Use **Publish repository** to choose the repository name and visibility. The [GitHub Desktop publishing guide](https://docs.github.com/en/desktop/adding-and-cloning-repositories/adding-an-existing-project-to-github-using-github-desktop) shows the same steps.

The source, installer and updater, release workflow, and **Versions** archive are included. Git ignores the root portable EXE, generated installers, and the **Local** folder. The first push containing the release workflow starts a build and publishes Setup under **Releases**. For an existing GitHub repository, push the updated `main` branch.

An existing Windows install can use this GitHub repository once its update source is configured. If its installer was built locally for this checkout, its updater can pick up the GitHub origin after publishing. Otherwise, install the first installer from GitHub once to configure the update source.

## Release an update

Commit the change and **push to `main`**. GitHub Actions assigns the version, compiles the pushed source, builds the installer, and publishes the installer, portable EXE, and SHA-256 manifest under **Releases**. When a Windows install has automatic updates enabled, it picks up the new release on its next check while the app is closed.

Older portable builds stay in the [commit archive](Versions/README.md). New automated installers and portable builds stay in GitHub Releases. See [AGENTS.md](AGENTS.md) for what to preserve when changing the release process.

## Project files

| File or folder | Purpose |
| --- | --- |
| [src](src/) | Windows interface, presets, and Codex integration |
| [Workflow.txt](Workflow.txt) | Bundled assignment instructions |
| [installer](installer/) | Windows Setup and the installed updater |
| [scripts](scripts/) | GitHub release publishing |
| [Build.ps1](Build.ps1), [Build-Installer.ps1](Build-Installer.ps1) | Portable EXE and installer packaging |
| [Versions](Versions/README.md) | Historical portable builds |
