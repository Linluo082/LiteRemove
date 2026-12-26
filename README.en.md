# LiteRemove 6.1.0 · Preview

[简体中文](README.md) · MIT · Windows 10/11 x64 with .NET Framework 4.8

Find apps from desktop shortcuts and review their native uninstall commands. No mouse hook, background service, sign-in task or unattended cleanup. Unsigned preview. Test in a disposable VM first.

## Shortcut mode

No dashboard on shortcut launch. Ambiguous matches offer manual selection. Recognized interactive Inno uninstallers may open directly. Other targets require confirmation. Matching MSI product codes and some vendor quiet commands offer Quiet uninstall. Quiet mode may skip data retention prompts. UAC still applies. Failures stop cleanup without automatic retries. Cleanup always requires separate selection.

## Start

1. Extract the EXE to a permanent folder. ZH and EN have different default languages. Switch temporarily in the lower left.
2. Home controls the shortcut menu. Open Apps to search desktop and Store apps together. Desktop shortcuts come first and common runtime libraries last. The shortcut menu is enabled on first launch and survives restarts. Turning it off on Home keeps it off. Right-click a .lnk file and choose Uninstall and clean up. Windows 11 may require Show more options.
3. Choose Next. Verify the app and publisher. Use Technical details to inspect the location and command. Save work first. A third-party uninstaller can request elevation and remove personal data. This tool cannot undo those changes. Cancel if unsure.
4. Review optional candidates after verified removal. Nothing is preselected. Store removal targets only the current user and skips additional cleanup.
5. Recovery can restore or permanently discard individual backups. Existing files are never overwritten. Backups use disk space until removed. Restoring a file does not reinstall an app.

## Removing the tool

Turn off Right-click uninstall on Home before moving or deleting the app. Close the app and delete its executable. Backups stay on your computer.

## Limits and privacy

Only direct .tmp, .cache or .bin files in Cache, Code Cache and GPUCache under an exact display-name folder in LocalAppData are considered, plus the matching broken desktop shortcut supplied at launch. Names do not prove ownership. No recursive folder, registry, service, driver, scheduled task or WMI removal. No process killing. Unsupported commands fall back to Windows Settings. Cancellation, timeout, nonzero exit or a remaining uninstall key block cleanup. Timeouts leave the uninstaller running.
Local plaintext backups and the latest 200 history entries (time, name and outcome) live in %LOCALAPPDATA%\RightClickUninstall\v6. No built-in telemetry. External uninstallers operate independently. Preserve backups if verification fails or the parent folder is missing. Report version, OS, steps and redacted errors without private paths or files.

## Build

Run `./build.ps1 -Test` in PowerShell 7 on Windows with Framework64 csc. Outputs go to bin/ZH and bin/EN. Tests use temporary files, simulated apps and temporary test registry keys. No real uninstall is performed. See [design notes](docs/project-memory/features/uninstall.md) and [changes](CHANGELOG.md).
