<p align="center"><img src="docs/images/hero-en.svg" width="100%" alt="LiteRemove shortcut menu illustration"></p>

<p align="center">
  <a href="https://github.com/Linluo082/LiteRemove/releases/latest/download/LiteRemove-EN.zip"><img src="docs/images/download-en.svg" width="240" alt="Download English"></a>
</p>

<p align="center"><a href="README.md">简体中文</a> · <a href="https://github.com/Linluo082/LiteRemove/releases/latest">Latest release</a> · <a href="LICENSE">GPL-3.0-only</a> · Windows 10 / 11 x64</p>

# LiteRemove · Right-click uninstaller for Windows

Right-click an app to open its own uninstaller. LiteRemove can back up and clean verified leftovers after removal. No background service is required.

> **Source version 0.9.0.** The download button points to the [latest published release](https://github.com/Linluo082/LiteRemove/releases/latest). Check its version before downloading. Right-clicking an EXE requires 0.6.0 or later.

## Where is the uninstall command?

Extract the ZIP to a folder you plan to keep. Open **LiteRemove.exe** once and check that **Right-click uninstall** is on. You can close the window.

**Windows 11** uses the classic menu. Right-click the file and choose **Show more options** first. On Windows 10, right-click the file directly.

| What you have | What to do |
| --- | --- |
| Desktop shortcut (.lnk) | Right-click → **Uninstall and clean up…** |
| Main program file (.exe) | Right-click → **Uninstall with LiteRemove…** → verify the app |
| No shortcut or a Microsoft Store app | Open LiteRemove → **Apps** → search by name |

![Windows 11 illustration: Right-click the desktop shortcut, choose Show more options, then Uninstall and clean up](docs/images/menu-en.svg)

**Delete** only removes the shortcut. The Home switch controls shortcuts, EXEs and Steam game links. EXE matching supports local fixed drives and excludes the Windows folder and reparse paths.

If several apps match, a small window ranks candidates by path, product and publisher. Check the name and publisher before continuing. A high score alone never triggers an uninstall.

### Did removal finish?

Open **History**, choose **Recheck**, select a row and click **Details**. For desktop apps, LiteRemove follows the launcher and observable children and checks the original uninstall entry and identifiable executables for up to about five minutes. Cleanup is reported separately. Timeouts never force the uninstaller to close.

Opening the main window rechecks pending records. Older entries only support name matching. No match does not prove all files are gone. Rechecks never delete files or registry values.

### What happens after confirmation? (0.9.0)

Save your work. LiteRemove requests a normal exit for verified standalone app windows. After five seconds it asks before forcing a close. Choose No to cancel. Force closing may discard unsaved work.

**Smart uninstall** defaults to on and keeps your previous quiet preference. Choose **Standard** or **Manual** for one app, or disable the switch on Home.

1. Verified quiet commands take priority. They may skip data choices, so back up important files first. Failed commands are never retried automatically.
2. Without a quiet command, LiteRemove can handle some standard English and Chinese wizard pages in the original foreground process. Examples include confirming removal, keeping personal data, skipping surveys and finishing.
3. **If the wizard pauses, review it and continue manually.** Focus changes, unfamiliar choices, elevated windows, multiple windows or delegated processes can stop automation. Approve Windows prompts yourself. Feedback pages may still appear. LiteRemove does not close browsers.

Steam, Store and portable removals are excluded from wizard automation.

**Steam games** → right-click a desktop game link (.url) → **Uninstall game via Steam…** → confirm in Steam. Other .url shortcuts may show the command but are rejected. Only standard links with a unique matching local registration are supported. Use Apps if the menu is missing. LiteRemove leaves Steam running and skips game folder cleanup.

### When no uninstall entry is found

Right-click the shortcut and choose the uninstall command. If there are no related apps, select **Check portable app**. Inspect any suggested uninstaller before running it. Unclear ownership blocks removal.

Close the app first. Only local fixed drives and dedicated folders matching the executable name (optionally versioned) are supported. Review the listed executable, matching components and personal desktop link. Settings are optional. Other files and folders stay in place.

**Back up and recycle** saves each file to the current backup location first. Errors stop the operation without undoing completed steps. Restore from the Windows Recycle Bin or individually to a new location from Backups. For missing uninstallers, file removal leaves registration, drivers and services intact. Reinstall and use the vendor uninstaller for full removal.

## See it in action

| Turn it on once | Find apps without shortcuts |
| --- | --- |
| ![Home switch](docs/images/home-en.png) | ![Search installed apps](docs/images/apps-en.png) |
| Close the window. The menu still works after you restart. | Search desktop and Store apps together. Apps with desktop shortcuts appear first. |

### Back up your own files before uninstalling

Use **Backups → Change** to choose a local or removable drive folder. New manual snapshots go into LiteRemove Backups inside it. Reset only affects future copies. Reconnect a missing drive under the same letter and refresh. Custom snapshots remain after uninstall. Cleanup backups stay in the default folder.

Open **Backups** and choose **Back up file** or **Back up folder**. Close active editors first. Wait for verification. Originals are unchanged. Local copies are unencrypted, so keep a separate off-device copy for important files.

Select a manual record, choose Restore selected and pick a destination. A new subfolder keeps originals intact. Right-click uninstall never prompts for manual backup.

### Automatic cleanup

Automatic cleanup on Home defaults to on for both desktop uninstall routes. Once removal is verified, eligible items are backed up and removed without a second prompt. Turn it off before uninstalling to keep leftovers. The shortcut menu switch is independent.

- Eligible items include verified caches, installer logs, broken personal desktop links and current-user Run or App Paths values pointing directly to a missing executable. Shared folders, complex commands, personal settings, services and scheduled tasks are excluded. Portable removal still requires confirmation.
- Before and after snapshots compare scoped files and registry values. New, changed or uncertain items stay untouched. History counts cover that scope only.
- Backup errors stop cleanup without reversing earlier steps. Check History. Select a record in Backups and click **Restore selected**. Caches and shortcuts return to their original paths. Install directory archives can be restored elsewhere. Registry backups are protected for the current Windows user. Restoring a startup entry can run an app at sign-in. Existing values are never overwritten.

The installed per-user copy takes priority for the menu and Windows entry. Avoid launching outdated copies.

![Recovery showing backup dates, sizes and restore controls](docs/images/recovery-en.png)

Screenshots show the actual interface with sample data. Backups can only restore files backed up by LiteRemove, not files deleted by another uninstaller.

## Get started

1. Download the English ZIP and choose **Extract All**. Put the folder somewhere permanent.
2. Run **LiteRemove.exe** once. When Home shows On, close the window. The menu works after restart. Keep the executable in place.
3. Right-click the app shortcut. On Windows 11, choose **Show more options** if needed.

**Unknown publisher?** This build has no digital signature, so Windows cannot verify its publisher. Check that you downloaded it from [Linluo082/LiteRemove](https://github.com/Linluo082/LiteRemove/releases/latest). Cancel if unsure or blocked. Keep security protections enabled.

## Before uninstalling

Save your work. Standard mode opens the vendor’s uninstaller. Check its options to keep personal files. Quiet mode is available for selected apps and may skip those prompts. Choose Standard if unsure.

To retain leftovers, disable Automatic cleanup on Home before uninstalling. Backups only restore files backed up by LiteRemove. It cannot reinstall programs or undo data loss caused by other uninstallers.

## Remove LiteRemove

Close other LiteRemove windows. Choose any one of these options.

- Search for LiteRemove in Windows Settings → Apps → Installed apps (Apps & features on Windows 10) and choose Uninstall.
- Open Help → Uninstall LiteRemove.
- If you created a LiteRemove desktop shortcut and the menu is on, right-click it and choose Uninstall and clean up.

Confirm removal of the executable, menu and Windows entry. Choose Yes to keep backups. Downloads, manuals, user-created shortcuts and local history remain. Turning off the menu alone keeps the program installed.

## Data and development

Version **0.9.0**. Requires .NET Framework 4.8. Backups and the latest 200 history entries stay in %LOCALAPPDATA%\RightClickUninstall\v6 for compatibility. No built-in telemetry.

Build with ./build.ps1 -Test in PowerShell 7 on Windows. [Design notes](docs/project-memory/features/uninstall.md) · [Changes](CHANGELOG.md)

[Licensing and provenance](OPEN_SOURCE.md) · [GNU GPLv3](LICENSE)

Beginning with v0.8.1, LiteRemove as a whole is licensed under the [GNU GPL version 3 only](LICENSE) (SPDX: GPL-3.0-only). Previous MIT grants remain valid for the material they covered. See [MIT-NOTICE.txt](MIT-NOTICE.txt) for the original copyright and permission notice. Commercial use and sale are permitted. Distribution of modified versions must comply with GPLv3. Provide complete corresponding source under section 6 when distributing binaries. This program comes without warranty.
