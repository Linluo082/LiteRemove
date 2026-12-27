# 开源与来源说明 / Licensing and provenance

自 v0.8.1 起，LiteRemove整体采用 [GNU GPL 第 3 版](LICENSE)（仅第 3 版，SPDX: GPL-3.0-only）。此前已按 MIT 发布的内容仍可按当时的授权使用。原有部分的版权与许可声明保留在 [MIT-NOTICE.txt](MIT-NOTICE.txt)。允许商业使用和销售。分发修改后的完整程序须遵守 GPL 第 3 版，分发二进制时须按第 6 条提供完整对应源码。本程序不提供担保。

Beginning with v0.8.1, LiteRemove as a whole is licensed under the [GNU GPL version 3 only](LICENSE) (SPDX: GPL-3.0-only). Previous MIT grants remain valid for the material they covered. See [MIT-NOTICE.txt](MIT-NOTICE.txt) for the original copyright and permission notice. Commercial use and sale are permitted. Distribution of modified versions must comply with GPLv3. Provide complete corresponding source under section 6 when distributing binaries. This program comes without warranty.

每个正式 ZIP 的 source 目录包含对应源码和构建脚本。进入该目录，在 Windows PowerShell 7 执行 ./build.ps1 -Test。源码也可从对应版本的 GitHub 标签下载。

Each release ZIP includes the corresponding source and build script under source/. Run ./build.ps1 -Test there using PowerShell 7 on Windows. The matching GitHub tag also contains the source.

## 设计调研 / Design references

以下项目用于比较功能和设计思路。本轮新增实现不包含这些项目的代码、图标、文案或二进制文件。链接不表示对方认可本项目。

The following projects informed the feature comparison. No source code, artwork, text or binaries from these projects are included in this update. No endorsement is implied.

- [Bulk Crap Uninstaller](https://github.com/BCUninstaller/Bulk-Crap-Uninstaller) · Apache-2.0 · 归属可信度 / ownership confidence
- [UnForge](https://github.com/zheerkhalid/unforge) · MIT · 备份与恢复 / recovery
- [Uninstall Context Menu](https://github.com/pardha-madala/uninstall-context-menu) · 未确认许可，仅作功能对照 / no license confirmed, feature comparison only
