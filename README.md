<p align="center"><img src="docs/images/hero-zh.svg" width="100%" alt="LiteRemove 桌面右键菜单示意图"></p>

<p align="center">
  <a href="https://github.com/Linluo082/LiteRemove/releases/latest/download/LiteRemove-ZH.zip"><img src="docs/images/download-zh.svg" width="240" alt="下载中文版"></a>
</p>

<p align="center"><a href="README.en.md">English</a> · <a href="https://github.com/Linluo082/LiteRemove/releases/latest">最新版本</a> · <a href="LICENSE">MIT</a> · Windows 10 / 11 x64</p>

## 右键菜单里的「卸载并清理」在哪里？

先解压并打开一次 **LiteRemove.exe**，确认首页显示「已开启」。回到桌面，找到**想卸载的软件快捷方式**（图标左下角通常有小箭头）。

**Windows 11**　右键点击软件快捷方式 → 点菜单底部的 **「显示更多选项」** → 选 **「卸载并清理…」**。

**Windows 10**　右键点击软件快捷方式 → 直接选 **「卸载并清理…」**。

![Windows 11 操作示意图：右击桌面软件快捷方式，点显示更多选项，再点卸载并清理](docs/images/menu-zh.svg)

> **别点「删除」**，那只会删掉快捷方式。右击桌面空白处、文件夹或程序本体（.exe）也找不到这个菜单。没有快捷方式？打开 LiteRemove →「软件列表」，搜索软件名称。

## 看看它怎么用

| 开启一次，重启后仍能用 | 没有桌面图标？按名称搜索 |
| --- | --- |
| ![首页右键开关](docs/images/home-zh.png) | ![软件列表和搜索框](docs/images/apps-zh.png) |
| 开启后就能关闭窗口，无需让程序一直运行。 | 普通软件和商店应用一起查，桌面上有快捷方式的软件优先显示。 |

### 想留下文件？卸载前先在主程序备份

**更改备份路径**：打开「备份与恢复」，点顶部「更改位置」，选择本机或移动硬盘上的文件夹，例如 D:\我的备份。LiteRemove 在里面新建 LiteRemove Backups。点「恢复默认」即可改回。此前的备份保留在原处，接回原盘符后点刷新即可查看。磁盘未连接时，程序会停止备份，不会改存其他位置。自选位置的备份在卸载本工具时也会保留。

1. 打开 LiteRemove → **备份与恢复** → 选 **备份文件** 或 **备份文件夹**。先保存并关闭正在编辑的文件。
2. 选择要留下的内容，确认后等待“备份完成”。原件不动，副本保存在所选位置，未加密。不要用它代替异地备份。
3. 以后选中「手动」记录 → **恢复文件** → 选保存位置。程序会在里面新建独立文件夹，不覆盖原件。

右键卸载不会询问是否手动备份。只有你勾选清理残留时，才会先保存「清理」备份。这类备份仍恢复到原位置，遇到同名文件会停止。

如果电脑上有多个副本，优先由当前用户 Programs 下的 LiteRemove 安装版管理菜单和 Windows 卸载项。不要再运行未升级的副本。

![备份与恢复展示备份时间、大小与恢复按钮](docs/images/recovery-zh.png)

上方为实际界面，软件名称和备份使用示例数据。备份与恢复只支持 LiteRemove 备份的文件，无法找回其他卸载程序删除的数据。

## 第一次使用

1. 下载中文版，右键点击压缩包，选择「全部解压」。把文件夹放在准备长期保存的位置。
2. 双击 **LiteRemove.exe**。首页显示「已开启」就可以关闭窗口。重启电脑后右键菜单仍然可用，请勿移动程序文件。
3. 右击想卸载的软件快捷方式。Windows 11 上看不到「卸载并清理」时，先点「显示更多选项」。

**看到“未知发布者”怎么办？** 程序没有数字签名，Windows 无法核实发布者身份。请检查下载地址是否来自 [Linluo082/LiteRemove](https://github.com/Linluo082/LiteRemove/releases/latest)。如果来源不明或系统拦截，请取消运行，不要关闭安全防护。

## 卸载前先保存工作

- **普通卸载**会打开软件自己的卸载程序。需要保留聊天记录、存档或设置时，请仔细看它提供的选项。
- **静默卸载**只在部分软件上提供，可能跳过保留数据的提示。不确定时选普通卸载。
- 卸载后如果找到可能残留的缓存，LiteRemove 会请你选择。拿不准就点「全部保留」，不影响已完成的卸载。
- 「备份与恢复」无法恢复未备份的数据，也不能重新安装软件。

## 怎样卸载 LiteRemove 本身？

先关闭其他 LiteRemove 窗口，再任选一种方式。

1. 打开 Windows「设置 → 应用 → 已安装的应用」（Windows 10 为「应用和功能」），搜索 LiteRemove，点「卸载」。
2. 打开 LiteRemove，点「使用帮助 → 卸载 LiteRemove」。
3. 如果创建了 LiteRemove 的桌面快捷方式，且首页开关已开启，右击这个快捷方式，选「卸载并清理」。

确认后会移除程序文件、对应的右键入口和系统卸载项。有备份时建议选择「是」保留。说明文件、下载包、自己创建的快捷方式和操作历史不会自动删除。仅关闭首页开关会保留软件。

## 版本和数据

当前版本 **0.2.1**。需要 .NET Framework 4.8。关闭程序后无需后台常驻。

备份和最近 200 条操作记录保存在本机 %LOCALAPPDATA%\RightClickUninstall\v6，不自动上传。保留已有目录名，以便继续读取备份。

开发者可在 Windows 的 PowerShell 7 执行 ./build.ps1 -Test。[工程说明](docs/project-memory/features/uninstall.md) · [更新记录](CHANGELOG.md)
