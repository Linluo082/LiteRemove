# v6 工程档案 / Design

C# 5，WinForms，.NET Framework 4.8。保留原工程的安装索引和快捷方式读取基础，使用系统编译器减少部署依赖。ZH/EN 编译常量设置初始语言，文案变更必须同时修改两种语言。统一源码、单文件、asInvoker。仅支持无参数或一个本地 .lnk。

Program → MainWindow → Engine → Vault / Journal。HKCU 快捷菜单指向当前 EXE。InstallIndex 读取 HKCU/HKLM 两种注册表视图，跳过系统组件，读取异常可能导致列表不完整。App 保存卸载条目或包标识。传统卸载复核命令，等待最多十分钟，仅退出 0 且卸载键消失才扫描。商店包经字符集校验后由系统 PowerShell 用 -Package 移除并复查，等待上限三分钟。程序不会自行请求全局管理员权限。

Item = 名称、路径、长度、SHA-256、备份位置。每个备份目录含 data 和 item.txt（三行分别为名称、原路径、散列）。仅处理界面传入的选择快照，异常停止，已完成项可单独恢复。散列用于内容校验，不能认证备份来源。文件系统检查和操作之间仍有竞争窗口。避免同时操作同一应用或使用他人提供的备份。历史 history.tsv 不充当事务日志。

Before release test on disposable Windows 10/11 VMs with snapshots. Exercise native cancellation, failure, timeout, reboot, permission denial, shared folders, junctions, disk full, interrupted backups, conflict restoration, Store apps, shortcut installation/removal, mixed DPI and both languages. Confirm no listener or Run entry is created. Restore the VM snapshot between destructive scenarios. No production install is part of the build.


## 页面回归检查

切页前解除 Resize 事件绑定，FitColumns 只操作触发事件且仍有完整三列的控件。在 PowerShell 设置 $env:RCU_SMOKE="1" 后运行 ./build.ps1 -Test 可用本机只读应用列表验证导航、刷新、搜索和语言切换。该测试仅检查不涉及删除或写入系统设置的交互。窗口消息异常须令测试失败。

首次打开默认注册当前用户快捷菜单。HKCU\Software\RightClickUninstall 下 ShortcutMenu 值为 0 时保持关闭。仅对名称、命令和图标均匹配的本工具菜单更新路径。测试使用独立临时键，结束后移除。

## 首页交互

首页 MenuBanner 中的 MenuSwitch 从 Integration.Owner 读取状态，点击后沿用 Integration.Change，再读回实际状态。首页不加载应用，只显示开关。Style.cs 共用界面颜色、按钮与列表绘制。使用帮助页只保留说明和恢复入口。测试在隔离的临时注册表键验证开关及关闭偏好。


## 软件列表

Catalog.Load 合并常规软件和当前用户商店包。仅在进入列表或处理快捷方式时读取。查找用户与公共桌面顶层快捷方式、网址及程序，依据名称和目标路径排序。常见运行库名称规则先于桌面匹配。自定义名称、无目标的链接及没有安装位置的应用可能漏排。排序不改变 Engine.Match 或卸载命令。按列可手动排序，刷新后恢复默认。商店读取失败仍保留普通软件。

## 6.1.0
Program → ShortcutFlow.Start → Engine.Run → Vault.Scan → MainWindow.Pick。右键路径同步等待，不加载商店应用。仅产品号一致的 MSI 或同一可执行文件登记的静默参数可选，执行前复核。Inno 文件名、配套数据及版本字段为启发式判断，不能保证一定显示确认。回退到 v6.0.5 可保留数据目录。

## 0.1.0

首次打开主窗口在 HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\LiteRemove 注册当前 EXE。系统 --uninstall、帮助按钮、自身 .lnk 和列表项进入 SelfRemoval.Ask。确认后系统 PowerShell 等待进程退出，校验文件再删除，按命令归属清理注册项。备份默认保留，明确两次选择才逐项删除，异常停止。系统禁用 PowerShell 时可能需手动清理。保留历史与已有数据路径。退回前先卸载并保留备份，再启动所需的旧程序。发布时手动指定 latest，按数字比对版本的客户端可能认为是降级。

## 0.1.1
原图 assets/LiteRemove.svg。构建时将同名 ICO 嵌入中英程序及测试程序。图标覆盖 16 至 256 像素，菜单和系统卸载项继续引用 EXE 的首个图标。
0.1.2 起，Windows 系统卸载项从程序集读取三段版本号。

## 0.2.0

主程序 Backup → ManualBackup.Save → ZIP 暂存并逐文件校验 → 目录改名发布。共用 Vault.Root，四行清单为 manual-1、原路径、SHA256、archive。旧三行记录继续走原有校验与恢复。手动恢复只写入用户选定目录下的新子目录。拒绝重解析点、加密文件、备份树、跨路径条目。不保存 NTFS 权限及备用数据流；恢复中断可能留下部分副本，源备份保留。右键入口不调用手动备份。卸载自身时默认保留两类记录。
Integration.Primary 优先固定安装位置，其次已有有效登记。副本跳过两个注册动作。回退前保留整个备份目录，旧版不识别四行清单。不要同时运行未修复的旧副本。


## 0.2.1

Locations 在应用数据目录原子写入 locations.txt。首行记录默认值或当前库，后续保留历史目录。自选库的 .literemove 标识必须匹配，避免误用同盘符其他介质。手动快照在目标库内暂存后提交，离线时停止。默认清理库、自选库独立，卸载不删除自选库。重新选择原父目录可接回已有库。

## 0.2.2
启动器返回 0 但安装记录仍在时，跟踪其仍存活的子进程，等待共用十分钟上限。无法确认则记录 Pending，右键入口不弹 -6，不清理。复查最多十秒，连续两次记录消失才通过。跨服务或已脱离的进程可能无法跟踪。

0.2.3 · Engine.Androws 仅识别已核对的应用宝登记项、启动器路径和卸载参数。Catalog 同步排序，保留多候选回退、确认与原清理范围。其他布局仍需手动选择。

## 0.3.0
Links.Find 替代厂商特例。Catalog 扫描个人与公共桌面，ShortcutFlow 按当前登记重查路径、产品信息和共享启动器包标识。命令只取自卸载登记。冲突、弱匹配或无结果进入 LinkPicker，手选后强制确认，不带入快捷方式清理。Vault 仍按原目录和图标核对。关联不落盘，无常驻，商店应用仍走列表。回退可换回原 EXE。

## 0.4.0
ShortcutFlow → LinkPicker（无相关候选）或缺失卸载器 → Portable.Scan。列表仅在图标可定位 EXE 时进入。核对固定卷、目录名、相邻 EXE、链接、宽松登记索引及文件哈希。只列同名文件和当前个人桌面链接，设置默认不选。拒绝共享、系统、连接点、超过 500 项的目录及单文件超过 512 MiB 的情况。独立卸载器仅定位，不自动运行。
Portable.Move 逐项调用 ManualBackup.Save，重新扫描后通过 IFileOperation 请求回收。PreDeleteItem 拒绝无回收标志的操作。失败即停，不自动回滚。快照沿用原格式与备份库；回退时换回原 EXE，文件可从回收站或手动备份恢复。安装登记只读，不处理服务、驱动、整目录或执行失败后的自动清理。

## 0.5.0
HKCU\Software\RightClickUninstall 下 AutoCleanup DWORD 缺省 1，0 跳过。与菜单独立。Engine.Run 启动前取 AutoClean 快照；主窗口和 ShortcutFlow 仅在返回 0 且登记消失后调用 Finish。固定卷目标消失、唯一归属、哈希不变才清理。限定当前用户桌面无参数链接、三类缓存目录的临时文件和独立安装目录安装日志。限 256 文件、单件 16 MiB、合计 64 MiB。无有效程序证据时保留。
Vault 原清理备份格式兼容。cleanup-1 为安装残留归档，registry-1 为当前用户 DPAPI 保护的 HKCU Run 字符串或 App Paths 默认值，不整键删除。备份失败即停，恢复启动项二次确认。回退前请先在新版恢复需要的新增格式备份，旧版无法识别；关闭首页开关可直接停用。未覆盖商店应用、绿色软件、计划任务及服务。

## 0.6.0
当前用户经典菜单新增 Software\Classes\SystemFileAssociations\.exe\shell\UninstallWithClean，随快捷方式开关管理。主程序启动时补齐，不覆盖已占用的 EXE 键。卸载和关闭开关仅清除命令属于当前副本的入口。回退前关闭开关，再替换 EXE，按需重开。未启用 Win11 一级菜单。
Program.IsExe 限定本地固定磁盘、无重解析点、非 Windows 目录。ShortcutFlow 只读取目标进行识别，调用登记命令前须确认。Links 排序不改变直达规则。AutoClean 在原范围内二次枚举，对比路径、创建与修改时间、长度、摘要和登记值；强关联且未改变才通过，其余保留。统计仅涵盖限定的候选范围，按原规则备份和恢复。许可与调研记录见 OPEN_SOURCE.md。

## 0.7.0
PreferQuiet 与 AutoCleanup 同键，缺省 1。ReviewPlan → Choose → Engine.Run。只认产品号一致的 MSI、核实的 Inno 或同程序登记的受限参数（含 NSIS /S）。免反馈选项仅保留登记值末尾允许的单一开关；不监控浏览器。失败不重试。
ExitApp 按独立安装目录、登记图标路径、当前会话及进程主窗口核实，5 秒后逐进程询问，拒绝即取消。后台进程、共享目录或无法识别时不主动结束。URL 菜单在 HKCU\Software\Classes\SystemFileAssociations\.url\shell\LiteRemove.Steam，按 System.Link.TargetUrl 筛选。SteamGames 只比较游戏 ID、唯一登记、客户端路径和完整参数，交给客户端后不宣称卸载成功，不自动清理。回退前关闭右键开关，换回旧版后再开启。无新增依赖。

## 0.8.0
沿用 PreferQuiet，无迁移。ReviewPlan 仅在开启、无静默命令、用户确认且为普通桌面应用时设置 Assist。Engine.Run 启动后以 MTA 线程使用 .NET Framework UIAutomationClient、UIAutomationTypes 和 WindowsBase；不引入外部包。仅首进程、同一路径、唯一前台窗口、可识别的标题和直接子控件。两次核对后调用 Toggle 或 Invoke，重复页面、异常、未知项、失焦即停，最多 10 次、120 秒。原退出码与登记复查仍决定清理。设置 LR_WIZARD_TEST=1 在交互桌面测试样例窗口，勿切换焦点。关闭智能自动卸载或换回旧版 EXE 可停用。回退至 0.6.0 前先关闭右键菜单移除 Steam 入口。

本机资源管理器验证发现 SystemFileAssociations\.url 的入口不可见。发布前改为 HKCU\Software\Classes\InternetShortcut\shell\LiteRemove.Steam，仅按扩展名过滤；非 Steam URL 在运行时拒绝。

## 0.8.1
GPL-3.0-only。正式包附 LICENSE、MIT-NOTICE.txt、OPEN_SOURCE.md 和 source 目录（对应标签源码）。CI 产物附构建输入。无配置迁移。历史许可保留。

## 0.9.0 · 2026-12-27

ShortcutFlow 与 MainWindow 共用 Removal.Run。桌面卸载共用约 300 秒等待预算，按父子关系跟踪可观察进程，最多五层。轮询间隔从 0.5 秒增至 2 秒、5 秒。原卸载项连续两次消失且已知目标文件检查通过才允许成功。卸载器可能共享，快捷方式也可能失效，二者状态仅供参考。跟踪失败、超时或异常退出均不会触发清理。系统授权、阻塞的系统调用可能超出预算，短命进程、脱离进程树的服务可能无法跟踪。清理仍走 AutoClean 的实时快照、归属和备份保护。

history.tsv 保留三列旧行。八列新行依次为时间、名称、状态、清理结果、随机任务 ID、原注册表项标识 SHA-256、内部阶段、详情。会话内互斥及临时文件替换保护同一用户的常规并发写入。主窗启动、进入历史和手动复查只读登记项，页面打开时轮询文件变化。旧记录仅匹配显示名，连续同名同秒的卸载成功和清理结果仅在展示时合并。历史复查不授权清理。退回 0.8.1 前先复制历史文件，旧程序写入时会忽略八列行。
