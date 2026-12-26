# DshStarter

English | [简体中文](README.zh-CN.md)

**Release: v0.1.0**

DshStarter is a Windows desktop launcher for DeepSeek Harness (`@deepseek-ai/dsh`). It bundles environment checks, dsh installation and maintenance, multi-instance Web services, plugin management, headless tasks and common command-line helpers into a single WinForms application.

> The application UI is currently in Simplified Chinese. Documentation is available in English and Chinese.

## Features

- **Overview dashboard**: shows dsh, Node.js/npm, DSH_HOME and API environment status, plus an explicit administrator-rights notice:
  - Without administrator rights: warns that global npm installs and similar operations may be affected.
  - With administrator rights: confirms that all features are available.
- **Node.js detection**:
  - Probes Node.js automatically or uses the path configured in Settings (`node.exe` or its folder).
  - Shows a prompt on every launch with the detection result and version number:
    - Auto-detected Node.js (with version and path).
    - Node.js detected through Settings.
    - Configured Node.js path missing/unusable.
    - Node.js not found at all.
    - Version below the recommended 24.22.3 or unrecognized version, with a warning.
  - Never blocks startup: even without Node.js you can continue into the application. A sidebar hint above the Settings button reminds you to configure Node.js there if it is already installed.
- **Web services**:
  - Enter a port in the **端口** (Port) field and click **启动服务** (Start Service) to start a dsh Web instance on that port.
  - Start multiple dsh instances on different ports; the start button stays enabled after a service starts.
  - A drop-down next to **打开界面** (Open UI) lists running Web services so you can choose which one to open. The drop-down and Open button are disabled (gray) when no service is running.
  - Captures tokenized URLs printed by dsh (`http://127.0.0.1:<port>/?token=...`) and opens them directly.
  - Scans and identifies `node.exe` listeners, recognizes HTML Web UIs (including token-protected dsh pages), and can stop external node listeners with confirmation.
  - Stopping a managed service only stops the selected port; closing the app offers to stop all managed services.
- **dsh installation and maintenance**:
  - Check the `latest`, `next` and `alpha` versions of `@deepseek-ai/dsh` from the npm registry.
  - Check all available versions (`npm view @deepseek-ai/dsh versions`).
  - Install the `latest`, `next` or `alpha` version, install a specific version, uninstall via npm, and view the resolved configuration (`--profile web --dump-config`).
  - Operations that change global npm packages require confirmation and show command output in the maintenance log.
- **Plugin management**:
  - Lists plugins in the `web` profile (`dsh plugin --profile web list --depth 0 --json`).
  - Check updates, update all, update the latest or a specific version, install and uninstall plugins.
  - Warns when a Web service is running before plugin changes.
- **Headless tasks**: runs one task with a headless dsh invocation, passing the task text as a single argument without shell splitting, with live output and cancellation.
- **Data and command-line tools**:
  - Open DSH_HOME, profile, sessions, work directory and log directories, or edit `cordis.patch.yml`.
  - Run quick commands or open an interactive CMD window in a chosen directory, with `node`, `npm` and `dsh` available.
- **Settings and work directory**:
  - Persistent settings in `%LOCALAPPDATA%\DshStarter\settings.json`.
  - Configure Node.js path override, dsh path override, auto-open browser, and the working directory.
  - Switch the working directory from the header of the main window.

## Requirements

### Running

- Windows 10 (version 1903 or later) or Windows 11, x64.
- Choose one build:
  - **.NET Framework 4.8 build**: uses the built-in .NET Framework 4.8 on supported Windows versions; no extra runtime installation needed.
  - **.NET 8 build**: requires the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (x64). It is a framework-dependent single-file executable.
- Node.js and npm are needed to install or run dsh. **Node.js 24.22.3 or newer** is recommended.
- `@deepseek-ai/dsh` can be installed from the app's **安装与环境** (Environment) page or manually:
  ```powershell
  npm install -g @deepseek-ai/dsh
  ```
- Optional environment variables:
  - `DEEPSEEK_API_KEY`: DeepSeek API key.
  - `DEEPSEEK_BASE_URL`: custom API base URL.
  - `DSH_HOME`: dsh data directory; defaults to `%USERPROFILE%\.dsh`.
- Administrator rights are not required, but global npm operations may require an elevated prompt or may fail without administrator rights.

### Downloading

Download prebuilt executables from the [Releases](https://github.com/KanbaraFu/dsh-starter/releases) page (release `v0.1.0`):

| Variant | File | Runtime requirement |
| --- | --- | --- |
| .NET Framework 4.8 | `DshStarter-framework48.exe` | Built into Windows 10 1903+ / Windows 11; no extra runtime |
| .NET 8 | `DshStarter-net8.exe` | .NET 8 Desktop Runtime (x64), framework-dependent single-file |

No installer is needed. Place the executable in any directory and run it.

## Build from Source

Prerequisites:

- .NET SDK 8.0 (supports building `net8.0-windows`, and `net48` when the .NET Framework 4.8 targeting pack is available).
- Windows with PowerShell.
- No third-party NuGet packages are used.

Build the project for both targets:

```powershell
dotnet build src\DshStarter\DshStarter.csproj -c Release
```

Build and publish the small distributable executables:

```powershell
.\build.ps1
```

Or build a single variant:

```powershell
.\build.ps1 -Variant Framework48
.\build.ps1 -Variant Net8
```

Outputs:

- `dist\framework48\DshStarter.exe` — .NET Framework 4.8 build (approximately 170 KB).
- `dist\net8\DshStarter.exe` — .NET 8 framework-dependent single-file build (approximately 330 KB).

The `dist\`, `bin\` and `obj\` directories are ignored by Git.

## Tests

The test project targets both `net48` and `net8.0-windows`. Build it first with `dotnet build tests\DshStarter.Checks\DshStarter.Checks.csproj -c Release`.

### Pure checks

```powershell
tests\DshStarter.Checks\bin\Release\net8.0-windows\DshStarter.Checks.exe
tests\DshStarter.Checks\bin\Release\net48\DshStarter.Checks.exe
```

Covers semantic versioning, version parsing, Node.js startup policy, argument quoting, JSON serialization, port rules, command arguments and the app version.

### Integration checks

```powershell
tests\DshStarter.Checks\bin\Release\net8.0-windows\DshStarter.Checks.exe --integration
tests\DshStarter.Checks\bin\Release\net48\DshStarter.Checks.exe --integration
```

Runs against the real Node.js, npm, dsh and npm registry using a temporary `DSH_HOME`. Requires Node.js and `@deepseek-ai/dsh` installed and available on `PATH`. The checks include starting two managed Web services concurrently, stopping one while the other keeps running, stopping all services, token URL capture, and stopping an external node listener.

The integration checks currently assert the local reference versions used during development: Node.js `24.22.3` and dsh `0.3.0-rc.1`.

### UI smoke checks

```powershell
tests\DshStarter.Checks\bin\Release\net8.0-windows\DshStarter.Checks.exe --ui dist\net8\DshStarter.exe
tests\DshStarter.Checks\bin\Release\net8.0-windows\DshStarter.Checks.exe --ui dist\framework48\DshStarter.exe
```

Launches the real executables, drives the WinForms UI through Win32 messages/mouse input and captures screenshots. The UI smoke test starts real dsh Web services on ports `3080` and `3081`, so both ports must be free. It temporarily writes test settings and restores the original `%LOCALAPPDATA%\DshStarter\settings.json` afterwards.

## Configuration and Data Locations

- Settings file: `%LOCALAPPDATA%\DshStarter\settings.json`
  - `WorkDir`: default working directory for dsh commands.
  - `DshPathOverride`: optional override for the dsh CLI path.
  - `NodePathOverride`: optional override for Node.js (`node.exe` or its folder).
  - `AutoOpenBrowser`: whether starting a Web service opens the browser automatically.
- DSH_HOME: `%DSH_HOME%` if set, otherwise `%USERPROFILE%\.dsh`.
- Web profile: `%DSH_HOME%\profiles\web`.

## Project Structure

```text
.
├─ src\DshStarter\
│  ├─ Core\             Core launcher logic, process/port/plugin/Web management, models and compat helpers
│  ├─ UI\               WinForms views, dialogs, controls and theme
│  ├─ Program.cs        Application entry point
│  ├─ DshStarter.csproj Multi-target project (net48; net8.0-windows)
│  ├─ app.manifest      .NET 8 manifest
│  └─ app.net48.manifest .NET Framework 4.8 manifest
├─ tests\DshStarter.Checks\
│  ├─ Program.cs        Pure and integration checks
│  └─ UiSmoke.cs        Real-executable UI smoke checks
├─ build.ps1            Build and publish script
├─ dsh.cmd              Batch launcher panel (supports latest / next / alpha checks and installs, etc.)
└─ .gitignore
```

## Notes

- The repository's `dsh.cmd` is a standalone batch launcher panel that supports checking and installing the `latest`, `next` and `alpha` versions, as well as listing all available versions via `npm view @deepseek-ai/dsh versions`.
- Installing, updating or uninstalling dsh and plugins changes the global npm environment and is always preceded by a confirmation dialog.
- Web service logs may contain access URLs with login tokens. Avoid sharing logs publicly.
- API keys and custom API base URLs are read from environment variables and are not stored in the settings file.

## Disclaimer

DshStarter is an unofficial third-party launcher and is not affiliated with, endorsed by, or sponsored by DeepSeek. DeepSeek and DeepSeek Harness are trademarks of their respective owners.

## License

Released under the [MIT License](LICENSE). Copyright (c) 2026 KanbaraFu.

## Changelog

- `v0.1.0`:
  - On the Environment page, replaced "Check latest version" with three buttons: "Check latest version", "Check next version" and "Check alpha version"; each queries the matching npm dist-tag and shows its version alongside a comparison with the currently installed version.
  - Replaced "Install latest" with three buttons: "Install latest version", "Install next version" and "Install alpha version", running `npm install -g @deepseek-ai/dsh@latest`, `@next` and `@alpha` respectively.
  - Added a "Check all available versions" button that runs `npm view @deepseek-ai/dsh versions` and displays the complete version list.
  - Added npm registry dist-tag querying and caching; clearing the cache now also clears the cached dsh tag versions.
  - Updated `dsh.cmd` with latest / next / alpha version checks and installs, the all-available-versions query, plus updated help text, cache clearing and install menu descriptions.
  - Bumped the version to `v0.1.0`.
- `v0.0.1`: initial release.
