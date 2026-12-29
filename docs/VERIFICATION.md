# 技术验证记录

本文件记录 OutOpen MVP 在真实 Windows 环境中的验证过程与结论，用来区分「代码写完了」「单元测试过了」和「在真机上确实能接管文件」。

- 验证日期：2026-11-22 ~ 2026-11-23
- 验证机器：Windows 10 专业版 19045.6466（x64）
- 运行时：.NET SDK 11.0.100，目标框架 `net10.0-windows`，运行时 `Microsoft.WindowsDesktop.App 10.0.15`
- 代码状态：`dotnet build OutOpen.sln` 0 警告 0 错误；`dotnet test OutOpen.sln` 通过 76、失败 0

## 1. 单元测试

```
dotnet test OutOpen.sln -v q --nologo
已通过! - 失败: 0，通过: 76，已跳过: 0，总计: 76
```

覆盖：类型识别与签名、临时文件/占用/稳定性校验、规则优先级、去重窗口、配置损坏恢复与数值 clamp、查看器可用/无关联/失效/稍后提醒、流水线全部状态（含回退与失败）、目录解析、路径脱敏、日志保留、宿主事件与配置重载。

测试中的外部启动全部使用假实现（`IFileLauncher`、`IDefaultProgramResolver`），不启动真实程序。

## 2. 本机环境探测

```
dotnet run --project src/OutOpen.Cli -- status
```

| 项目 | 结果 |
| --- | --- |
| 微信 PC 版 | 目录存在：`C:\Users\33502\Documents\WeChat Files\wxid_x6eaxxil577p22\FileStorage\File`（3.x 布局） |
| QQ（NT） | 目录存在：`C:\Users\33502\Documents\Tencent Files\3350202397\nt_qq\nt_data\File` |
| 钉钉 / 百度网盘 / 阿里云盘 / Telegram | 本机未安装或目录不同，界面显示「未启动 / 未找到」，没有假装可接管 |
| OneDrive | 目录存在（`C:\Users\33502\OneDrive`），默认关闭 |

## 3. 文件识别与查看器检测

对微信目录里一份真实 Word 文档执行 `outopen check`：

```
文件：C:\Users\33502\Documents\WeChat Files\wxid_x6eaxxil577p22\FileStorage\File\2025-06\实践活动1.docx
存在：True
扩展名：.docx
识别类型：Word 文档（Document）
MIME：application/vnd.openxmlformats-officedocument.wordprocessingml.document
文件签名：ZIP / OOXML
签名匹配：是
支持类型：是
完整性校验：通过
规则结论：ExternalOpen — Word 文档 的默认策略：外部打开
查看器：Available — 已关联默认程序：Word
```

`outopen viewers .md`：本机 `.md` 已关联 MaxInk（`C:\Users\33502\AppData\Local\MaxInk\maxink.exe`），同时列出 MaxInk / Notepad++ / Obsidian / VS Code 的官方入口与核验日期。`.pdf` 本机默认程序是 PDFGear。

## 4. 端到端接管验证（微信）

在微信接收目录投放一个 Markdown 文件：

```
C:\Users\33502\Documents\WeChat Files\wxid_x6eaxxil577p22\FileStorage\File\2025-06\OutOpen-接管验证-20261122.md
```

约 6 秒后（稳定性等待 2 秒 + 去抖）日志出现：

```
2026-11-22 23:53:27.015 +08:00 [INFO ] [pipeline] 已打开：wechat
  %USERPROFILE%\Documents\WeChat Files\wxid_***\FileStorage\File\2025-06\OutOpen-接管验证-***.md
  （pid 30232，系统默认程序）
```

MaxInk 被拉起并打开该文件；概览页「处理记录」+1，事件页显示「已打开」。这条记录同时证明：目录监听 → 稳定性等待 → 识别 → 规则 → Shell 启动 → 日志脱敏全链路可用。

## 5. 暂停与恢复

| 操作 | 日志/结果 |
| --- | --- |
| 点击「暂停接管」 | `23:56:39.767 [host] 已暂停接管`，概览页变为橙色「已暂停」胶囊 |
| 暂停期间投放 `OutOpen-pause-check.md` | 没有被打开，也没有产生打开记录 |
| 点击「恢复接管」 | `23:57:21.468 [host] 已恢复接管` |
| 恢复后投放 `OutOpen-third-check.md`、`OutOpen-resume-immediate.md` | 分别被打开（pid 29736 / 1344） |

说明：恢复后约 1 秒内立即写入的文件有一次未被捕获，之后两次复测均正常。这属于监听器重启后的极短窗口，已记录在案，不把它当成「已完全验证」的时序保证。

## 6. 重复事件

先投放 `OutOpen-dup-check.md`（被正常打开），删除后 1 秒内重建同名文件，同一去重窗口（8 秒）内：

```
23:59:36  重复忽略  OutOpen-dup-check.md  短时间内的重复事件，已忽略
```

日志中没有第二次启动外部程序的记录，符合「同一文件短时间只处理一次」的设计。

## 6.1 校验与回退实测（补充）

**不完整文件不打开**：向微信接收目录写入 0 字节的 `OutOpen-empty-check.md`，等待稳定性检查后：

```
00:49:42 [WARN ] [pipeline] 校验失败：wechat %USERPROFILE%\...\OutOpen-empty-check.md → 文件为空（0 字节），可能尚未写入完成
```

事件页显示「校验未通过 / 文件为空（0 字节），可能尚未写入完成」，没有启动任何外部程序（截图 `docs/screenshots/13-validation-events.png`）。临时后缀（`.part`、`.crdownload` 等）的文件在候选阶段就被过滤，不会触发打开。

**失败安全回退**：把 `config.json` 中 `.md` 的 `targetProgram` 指向不存在的 `C:\NoSuchFolder\missing-viewer.exe`，重启后投放 `OutOpen-fallback-check.md`：

```
00:51:19 [WARN ] [pipeline] 指定程序启动失败，已回退系统默认程序：wechat %USERPROFILE%\...\OutOpen-fallback-check.md（指定的程序不存在：C:\NoSuchFolder\missing-viewer.exe）
```

事件页显示「回退打开 / 指定的打开程序不可用，已回退到系统默认程序打开」，文件最终由 MaxInk 打开（截图 `docs/screenshots/15-fallback-events.png`）。测试后已把配置恢复为原值。

## 6.2 安装向导与卸载实测（补充）

用 Inno Setup 6.7.3 编译 `installer/OutOpen.iss`，生成 `dist/OutOpen-0.1.2-setup.exe`（约 2.6 MB，内置简体中文语言文件与自绘向导图）。

**安装向导选项**：图形安装时在「附加选项」页分别验证两个选项的独立效果。

| 选项 | 勾选 | 不勾选 |
| --- | --- | --- |
| 创建桌面快捷方式 | 生成 `%USERPROFILE%\Desktop\OutOpen.lnk` | 不生成（实测该路径不存在） |
| 开机自动启动（静默运行在系统托盘） | `HKCU\...\CurrentVersion\Run\OutOpen` = `"C:\Users\...\Programs\OutOpen\OutOpen.exe" --tray` | 无该注册表值 |

安装完成后 `%LOCALAPPDATA%\Programs\OutOpen` 与开始菜单三个快捷方式（OutOpen、OutOpen 命令行、卸载 OutOpen）总是创建；静默安装（`/VERYSILENT`）按设计不创建桌面快捷方式与自启动项。

**卸载**：程序运行中卸载时，卸载器通过 `OutOpen.exe --quit` 让实例退出，exit 0；程序未运行时同样 exit 0（约 5 秒）。卸载会清理程序目录、开始菜单/桌面快捷方式与自启动项，但保留 `%LOCALAPPDATA%\OutOpen` 下的配置、日志与推荐库。

**修复记录**：早期 `--quit` 只在「已有实例」分支生效，没有实例时会被当成一次正常启动，导致无窗口的卸载流程挂起。已改为在创建互斥量之前处理 `--quit`，并用 20×100ms 重试等待对方完成启动；修复后 `dotnet build` 0 警告 0 错误、`dotnet test` 76 通过。

截图：`docs/screenshots/20-installer-welcome.png`、`21-installer-license.png`、`22-installer-options.png`、`23-installer-finish.png`。

## 6.3 GUI 启动方式与安装布局（0.1.2 修复）

用户反馈：双击安装后的 EXE 先出现控制台窗口，关闭终端时软件本体也退出。排查确认这是**打包布局缺陷**，不是启动代码问题：

- GUI 是 `src/OutOpen.App`（`OutputType=WinExe`，PE subsystem=2）；CLI 是 `src/OutOpen.Cli`（AssemblyName `outopen`，PE subsystem=3）。
- 早期 Inno 脚本把 `publish\cli\outopen.exe` 装到 `{app}`，与 GUI 的 `{app}\OutOpen.exe` **只差大小写**。Windows 文件系统不区分大小写，安装时 CLI 覆盖了 GUI —— 安装目录里只剩控制台程序 `outopen.exe`。
- 实测（0.1.1 安装目录）：`%LOCALAPPDATA%\Programs\OutOpen\OutOpen.exe` 的 PE subsystem = **3**，`OutOpen.deps.json` 属于 GUI 而可执行文件属于 CLI，双击自然先弹控制台。

修复内容（0.1.2）：

1. CLI 安装到 `{app}\cli\outopen.exe`，开始菜单「OutOpen 命令行」指向该路径；卸载时清理 `{app}\cli`。
2. `App.OnStartup` 最先调用 `FreeConsole()`：即便被宿主挂到控制台，也主动脱离，保证进程与终端生命周期无关。
3. GUI 日志只走 `FileAppLog`（`%LOCALAPPDATA%\OutOpen\logs\outopen-yyyyMMdd.log`），不依赖 `Console`；`ConsoleAppLog` 仅供 CLI 使用。
4. 新增 `scripts/run-app.ps1`：构建后用 `Start-Process` 独立启动，开发时不再用 `dotnet run` 当日常入口。
5. 新增 `scripts/verify-packaging.ps1`，在 CI 的 installer job 中校验：GUI 产物 subsystem 必须为 2、CLI 必须为 3。

验证结果（0.1.2）：

- `dotnet build OutOpen.sln` 0 警告 0 错误；`dotnet test` 76 通过。
- `pwsh scripts/verify-packaging.ps1`：`OK  GUI 子系统：publish/app/OutOpen.exe`、`OK  控制台子系统：publish/cli/outopen.exe`。
- 安装后目录同时存在 `OutOpen.exe`（subsystem=2）与 `cli\outopen.exe`（subsystem=3）；双击 GUI 只出现主窗口，任务管理器里没有 `conhost.exe` 子进程。
- 从命令行启动 GUI 后关闭该终端，GUI 继续运行；`OutOpen.exe --quit` 可正常退出。
- `cli\outopen.exe status` 正常工作，输出与源码构建一致。
- 自启项指向桌面宿主：`cli\outopen.exe autostart on` 写入的是 `"...\Programs\OutOpen\OutOpen.exe" --tray`，而不是 CLI 自身（CLI 会解析 `..\OutOpen.exe`；早期版本误把 `cli\outopen.exe` 写进启动项，会拉起控制台进程，已修复）。
- 卸载回归：静默卸载 `exit 0`，程序目录、开始菜单、桌面快捷方式与 Run 键都清理，`%LOCALAPPDATA%\OutOpen`（config/logs/viewer-catalog）保留。

## 6.4 网盘类来源适配（0.1.3）

本机没有安装任何网盘客户端，因此这一节的结论是「路径模板 + 单元测试级验证」，不是端到端实测：

| 应用 | 内置候选目录 | 下载中文件过滤 | 本机状态 |
| --- | --- | --- | --- |
| 百度网盘 | `Documents\BaiduNetdiskDownload`、`%USERPROFILE%\BaiduNetdiskDownload`、`Downloads\BaiduNetdiskDownload` | `.baiduyun.uploading.cfg`、`.downloading`、`.part` | 未安装 |
| 阿里云盘 | `Documents\阿里云盘`、`Documents\AliyunDrive`、`%USERPROFILE%\阿里云盘` | `.downloading`、`.blob` | 未安装 |
| 夸克网盘 | `Documents\夸克网盘`、`Documents\Quark`、`Downloads\夸克网盘` | `.downloading`、`.part` | 未安装 |
| 115 网盘 | `Documents\115网盘`、`Downloads\115网盘` | `.downloading`、`.part` | 未安装 |
| 腾讯微云 | `Documents\腾讯微云`、`Documents\Weiyun` | `.downloading` | 未安装 |
| 坚果云 | `Nutstore Files`、`Nutstore`、`Documents\Nutstore` | 排除 `.nutstore`、`node_modules` | 未安装 |
| OneDrive | `%USERPROFILE%\OneDrive`、`OneDrive - *` | `.downloading`、`.tmp` | 未启用同步 |

配套改动：

1. 「来源应用」页每个应用新增 **「+ 添加下载目录」**：网盘客户端允许自定义下载位置，用户选中的目录写入 `config.json` 的 `sources.<id>.extraFolders`，保存后立即重启监听。
2. 下载中占位符扩展名（`.downloading`、`.baiduyun.uploading.cfg`、`.qdl`、`.pd` 等）加入临时文件规则，落盘过程中不会被打开。
3. 新增 6 个测试（`CloudDriveTests`）：网盘条目存在且默认关闭、候选目录非空、占位符判定、`extraFolders` 解析与配置往返、缩略图排除项。`dotnet test` 通过数 86。

**自定义目录端到端验证**（用假目录代替未安装的客户端）：在 `%USERPROFILE%\Documents\QuarkCustom` 作为「夸克网盘」的附加下载目录，配置启用 quark 并投放 `OutOpen-quark-check.md`：

- 日志：`[adapter] 适配器 夸克网盘 已启动，监听 2 个目录` → `[pipeline] 已打开：quark %USERPROFILE%\Documents\QuarkCustom\OutOpen-quark-check.md（pid 24508，系统默认程序）`
- 事件页显示「已打开 · OutOpen-quark-check.md · Markdown 文档」，来源页显示两个监听目录与「移除」按钮
- 截图：`docs/screenshots/30-cloud-sources.png`、`docs/screenshots/31-cloud-event.png`
- 验证后已删除测试目录、关闭 quark、保留配置

## 6.5 图标统一与桌面图标刷新（0.1.4）

0.1.3 只替换了程序资源图标，安装后桌面仍可能显示旧图，原因有两层：

1. 开始菜单的「OutOpen 命令行」「卸载 OutOpen」两个快捷方式没有显式 `IconFilename`，前者显示 cmd 图标、后者依赖卸载器自身图标；
2. Windows Explorer 的图标缓存（`%LOCALAPPDATA%\IconCache.db`、`IconCache\iconcache_*.db`）按快捷方式路径缓存旧图，替换 exe 后不会自动失效。

0.1.4 的处理：

- `installer/OutOpen.iss` 给所有快捷方式加 `IconFilename: "{app}\{#AppExeName}"; IconIndex: 0`；
- 安装向导侧栏图重绘为 `v0.1.4 MVP`，与 exe、安装包、卸载器共用同一 `outopen.ico`（16–256 多尺寸，已去除白边）；
- 本机验证：清空 iconcache 并重启 Explorer 后，用 `SHGetFileInfo` 提取桌面快捷方式、开始菜单三个快捷方式、`OutOpen.exe`、`unins000.exe`、`setup.exe` 的图标均为新图标（截图 `docs/screenshots/20-installer-welcome.png`）；
- 若个别机器仍显示旧图，删除 `%LOCALAPPDATA%\IconCache.db` 与 `%LOCALAPPDATA%\Microsoft\Windows\Explorer\iconcache_*.db` 后重启 Explorer，或注销重登一次。

## 6.6 大压缩包与网盘下载（0.1.5）

问题：网盘里的超大压缩包会被 512 MB 上限拦下；而且压缩包原来默认「不接管」，用户只能退回网盘的在线解压/预览。

改动：

- 大小上限拆成两档：`MaxFileSizeMb`（普通文件，默认 512）与 `MaxArchiveSizeMb`（zip／7z／rar，默认 8192），两者都支持 `0 = 不限制`，范围 0–102400；
- 压缩包默认动作由「不接管」改为「外部打开」；配置版本升到 2，旧配置里的 zip／7z／rar 若为跳过会自动迁移为外部打开（用户仍可在「文件规则」里改回）；
- zip 额外做完整性校验：在文件尾部 64 KB 内查找 EOCD（`PK\x05\x06`），没有则判为 `IncompleteArchive`，避免把下载中的压缩包交给解压软件；
- 设置页新增「压缩包上限（MB）」，「普通文件上限」同步支持 0；
- 命令行 `outopen check <file>` 使用同一套规则。

测试：`dotnet test` **92 通过**（新增压缩包独立上限、超过压缩包上限、0 不限制、zip 缺目录记录、zip 完整通过、旧配置迁移等用例）。

实测：

1. 生成 700 MB 的合成 zip（尾部带 EOCD），`outopen check` 输出「完整性校验：通过」「规则结论：ExternalOpen — ZIP 压缩包 的默认策略：外部打开」「查看器：Available — Bandizip」；
2. 把该文件放进夸克自定义下载目录（`C:\Users\33502\Documents\QuarkCustom`）并启用夸克来源，日志记录：
   `12:21:14.160 [pipeline] 已打开：quark %USERPROFILE%\Documents\QuarkCustom\OutOpen-big-archive-check2.zip（pid 20344，系统默认程序）`
   Bandizip 实际启动；事件页截图见 `docs/screenshots/32-cloud-archive.png`。

## 6.7 QQ 系统下载目录 / 右键打开本地文件 / 推荐库改版（0.2.0）

本机环境：Windows 10 19045，QQ NT 9.9.38-55123（安装目录 `C:\Program Files\Tencent\QQNT`），OutOpen 0.2.0。

**根因**：QQ 更新后把接收文件保存到系统「下载」文件夹（`%USERPROFILE%\Downloads`），不再放进旧目录 `Documents\Tencent Files\*\nt_qq\nt_data\File`；OutOpen 旧版只监听后者。检查 QQ 目录发现 `nt_data` 下只有 File/FileRecv 等旧目录，`UserDataInfo\qq` 下的下载路径配置未设置（沿用系统下载目录）。

**修复**

1. `SourceAppDefinition.WatchesSystemDownloads`（QQ、Telegram 为 true）；`SourceSettings.WatchDownloadsFolder` 默认继承来源定义；`FolderResolver.ResolveFolders` 通过 `SystemDownloadFolder.GetPath()`（`SHGetKnownFolderPath(FOLDERID_Downloads)`）追加系统下载文件夹，并对目录做去重（去掉结尾反斜杠）。
2. `OutOpenConfig.CurrentVersion = 3`：旧配置迁移时对 `WatchesSystemDownloads=true` 且用户未显式设置的应用写入 `watchDownloadsFolder = true`（微信保持 false）。
3. `OutOpenHost`：运行中保存设置新增监听目录会立刻补扫该目录最近 30 分钟（上限 20 个）；`ScanRecent(minutes)` 变为 public；概览页新增「扫描最近 10 分钟的文件」按钮；命令行新增 `outopen scan [分钟]`。
4. 右键菜单：`ExplorerIntegration` 写 `HKCU\Software\Classes\*\shell\OutOpen`（默认值「用 OutOpen 打开」、`Icon`、`command` = `"OutOpen.exe" --open "%1"`）和 `HKCU\Software\Classes\Applications\OutOpen.exe\shell\open\command`，默认开启（设置 → 启动与后台 可关；仅写 HKCU）。主程序 `--open <文件>`：已有实例时通过 `InstanceChannel`（命名管道 `OutOpen.Commands.v1`，CurrentUserOnly）转发给常驻实例，自己立即退出；常驻实例调用 `HandleManual`（来源 manual）。
5. 推荐库 v2（`ViewerCatalog.Version = 2`，旧文件自动替换）：首选全部为免费开源——pdf→SumatraPDF(GPL-3.0)，docx→LibreOffice(MPL-2.0)，md→MarkText(MIT)，zip→7-Zip(LGPL-2.1)，png→ImageGlass(GPL-3.0)；备选只保留免费档（PDFgear、ONLYOFFICE、Obsidian 个人免费、Zettlr、NanoZip、PeaZip、Windows 照片、VS Code）。展示 License，第一项标「★ 首选推荐」，无论系统是否已有关联；已移除 Adobe/WPS/WinRAR/MaxInk。官方入口核验日期 2026-12-26（HTTP 200；PDFgear 的 /download.htm 404 已改为只给官网首页）。

**验证记录（2026-12-26）**

- `dotnet build OutOpen.sln`：0 警告 0 错误；`dotnet test`：**102 通过，0 失败**（新增 10 个测试：QQ 下载目录解析/关闭/迁移、推荐首选与许可证、v1 推荐库替换、右键命令格式、命名管道往返与无监听）。
- 静默卸载 0.1.5 → 安装 0.2.0 成功（exit 0）；启动后 `config.json` 为 `version=3`、`sources.qq.watchDownloadsFolder=true`，`viewer-catalog.json` 为 `version=2` 且不含 adobe。
- `outopen sources`：QQ 监听目录 = `...\Tencent Files\3350202397\nt_qq\nt_data\File` 与 `C:\Users\33502\Downloads`（用户旧配置里手填的 Downloads 已被去重）。
- **QQ 下载 PDF/Word 实测**：在 `C:\Users\33502\Downloads` 新建 `OutOpen-QQ-下载目录验证-20261226.docx`（合法 OOXML，960 字节）→ 日志 17:29:07 `[pipeline] 已打开：qq %USERPROFILE%\Downloads\OutOpen-QQ-下载目录验证-***.docx（pid 26432，系统默认程序）`；`outopen check` 显示「查看器：Available — 已关联默认程序：Word；首选推荐 LibreOffice」。
- **监听目录之外的本地文件**：`C:\Users\33502\Documents\OutOpen-本地发出文件验证-20261226.txt` 通过 `OutOpen.exe --open "<路径>"` 打开 → launcher 8 秒内以 exit 0 退出、GUI 保持单实例；日志 17:29:25 `[pipeline] 已打开：manual %USERPROFILE%\Documents\OutOpen-本地发出文件验证-***.txt（pid 4788，系统默认程序）`。
- 注册表（.NET Registry 直读，避免 PowerShell 通配符扫 Classes）：`HKCU\Software\Classes\*\shell\OutOpen\command` = `"C:\Users\33502\AppData\Local\Programs\OutOpen\OutOpen.exe" --open "%1"`；`HKCU\Software\Classes\Applications\OutOpen.exe\shell\open\command` 同。
- UI 截图：`docs/screenshots/33-sources-0.2.0.png`（QQ 监听两条目录）、`34-viewers-0.2.0.png`（首选 SumatraPDF + 许可证）、`35-overview-0.2.0.png`（新增扫描按钮）。
- 注意：0.2.0 时点击 QQ 内「预览/腾讯文档」仍不拦截（当时结论是不注入进程做不到）；0.2.1 已通过 QQEX 预览窗口拦截解决，见 §6.8。

## 6.8 QQ 单击文件 → 拦截腾讯文档预览（0.2.1）

**用户问题**：在 QQ 里单击/双击收到的 docx，仍然打开 QQ 自带「腾讯文档」预览，而不是本地查看器；右键入口不算解决。

**根因**：QQ NT 收到文件后，单击文件卡片会拉起 `QQEX.exe --loadapp=exApp --exApp=QQEXDOC` 的 `Chrome_WidgetWin_1` 顶层窗口，标题就是文件名（如 `xxx.docx`），内容走腾讯文档在线渲染。OutOpen 只监听文件系统，不感知这个窗口，所以完全没有参与。

**实现（不注入进程，纯窗口级外部拦截）**：`src/OutOpen.Core/Integration/QqPreviewInterceptor.cs`、`PreviewPathResolver.cs`，由 `OutOpenHost` 启停（配置项 `settings.interceptQqPreview`，默认 true；设置页可关）。

1. 每 500 ms 用 `EnumWindows` 枚举可见顶层窗口：类名 `Chrome_WidgetWin_1`、标题是「文件名 + 可选后缀（ - 腾讯文档 / - QQ / - QQNT）」且扩展名受支持、窗口所属进程为 `QQEX`（或路径含 QQNT 的 `QQ`）。
2. 用标题里的文件名，在监听目录 + 系统下载 + 桌面 + 文档 + 用户目录 + OneDrive 里找本地同名文件（先直接子文件，再 BFS 取最新修改的，默认 1.8 s 预算，跳过符号链接）。
3. 用 `RulesEngine.Decide` 评估 `OpenTrigger.QqPreview`（按自动触发处理：暂停/自动打开开关/来源是否启用/扩展名/高级规则/默认策略都会生效）。判定为 Skip 就不动 QQ 窗口。
4. 判定可接管：`PostMessage(hwnd, WM_CLOSE)` 关掉腾讯文档预览窗口，按同一份本地文件继续走 `InterceptPipeline`（去重、校验、默认程序/指定程序）；日志 `[qq-preview]` 记录拦截与命中文件，`[pipeline]` 记录打开结果。
5. 找不到本地文件时不关窗口（保留 QQ 预览），日志记一次「保留 QQ 自带预览」，避免误伤。

**现场证据（2026-12-26，本机 QQ NT 9.9.38-55123）**

- 点击 QQ 文件卡片（`6-基于MediaPipe手指关键点检测的手势识别开发实验指导手册新.docx`，本地文件在 `C:\Users\33502\Downloads`）：
  - `17:55:03.758 [INFO ] [qq-preview] 已拦截 QQ 腾讯文档预览「...手册新.docx」，本地文件：C:\Users\33502\Downloads\...手册新.docx`
  - `17:55:03.918 [INFO ] [pipeline] 已打开：qq %USERPROFILE%\Downloads\...手册新.docx（pid 34556，系统默认程序）`
  - 1 秒后复查：QQEX 预览窗口消失，QQ 主窗保留；Word 窗口激活显示该 docx。
- 事件页截图：`docs/screenshots/36-qq-preview-intercept.png`。
- 单元测试：新增 `QqPreviewTests`（标题识别 4 正例 / 5 反例、QqPreview 按自动规则处理、来源停用跳过、默认开启、路径解析直接/嵌套/取最新），`dotnet test` **117 通过，0 失败**；`dotnet build OutOpen.sln` 0 警告 0 错误。

**边界**：仍不注入 QQ 进程、不碰腾讯文档在线服务；只有「QQEX 弹出本地文件名预览窗口且本地能找到同名文件」才会拦截。QQ 主窗里直接内嵌的小图/卡片、无本地文件的消息、以及重命名过的文件不在拦截范围（找不到同名文件会保留 QQ 预览并在日志留痕）。

## 7. 13 条验收对照

| # | 计划书验收项 | 状态 | 证据 |
| --- | --- | --- | --- |
| 1 | 识别常见文件类型 | 通过 | `outopen types` 17 种；`check` 对真实 docx 识别为 Word/ZIP-OOXML；76 个测试含签名识别 |
| 2 | 调用系统默认应用打开 | 通过 | 微信目录 .md 交给 MaxInk（pid 30232）；`check` 显示 docx 默认程序 Word、pdf 默认 PDFGear |
| 3 | 配置打开规则 | 通过 | 文件规则页可改「外部默认/指定程序/不接管」并保存到 `config.json`；规则优先级有单元测试 |
| 4 | 管理来源应用接管状态 | 通过 | 来源页逐个启用/停用；停用来源后 `source-disabled` 规则生效（测试） |
| 5 | 识别重复事件 | 通过 | 实证见第 6 节，事件页「重复忽略」 |
| 6 | 不打开未下载完的文件 | 通过（实测 + 测试级） | 稳定性等待 + 临时后缀过滤 + 0 字节/占用检测；真实投放 0 字节文件被「校验未通过」拦下（第 6.1 节）；未做真实弱网下载实验 |
| 7 | 失败安全回退 | 通过（实测 + 测试级） | 指定程序不存在时实测回退系统默认并成功打开（第 6.1 节）；两者都失败只记录；不阻断来源应用 |
| 8 | 至少一个应用实际适配验证 | 微信：通过；QQ：部分 | 微信目录真实接管成功；QQ 目录存在但本机无新接收文件，仅验证目录与候选文件识别，未验证点击级拦截 |
| 9 | 后台运行与暂停 | 通过 | 托盘常驻；暂停/恢复见第 5 节；关闭窗口最小化到托盘 |
| 10 | 退出/卸载不破坏文件关联 | 通过（代码与设计） | 全仓库无 `ClassesRoot` 写入、无关联修改 API（grep 0 命中）；仅写 `HKCU\...\Run` 自启项；卸载脚本只删程序与快捷方式，保留配置 |
| 11 | 缺少查看器时给出推荐 | 通过 | 查看器推荐页；`Available/NoAssociation/Broken/PackagedApplication` 四态；测试覆盖无关联与稍后提醒 |
| 12 | `.md` 缺查看器时推荐 MaxInk | 通过 | 推荐库 `.md` 第一优先为 MaxInk（官方产品页/下载页，核验 2026-11-22）；本机恰好已安装 MaxInk 并作为默认程序 |
| 13 | 用户可拒绝推荐且不擅自安装/改关联 | 通过 | 「稍后提醒 / 不再提醒 / 恢复推荐」写入 `recommendationStates`；全仓库无下载/安装代码，无网络调用（grep 0 命中） |

## 8. 未验证 / 已知限制

1. **点击级拦截未做**：Windows 无通用官方接口，第一版只监听落盘目录；微信内点击预览不会经过 OutOpen。计划书要求的「逐个应用验证」在此如实记录：微信目录级接管已验证，点击级未验证。
2. **QQ 接收文件未实测**：本机 `nt_qq\nt_data\File` 只有缩略图缓存，没有新接收文件；目录解析正确，但「接收文件落盘 → 自动打开」未实测。
3. **微信 4.x 布局**：适配器已内置 `xwechat_files\*\msg\file` 模板，本机未出现该目录，未验证。
4. **恢复后瞬时文件**：见第 5 节说明。
5. **打包应用（Store）**：只能检测到 `PackagedApplication` 状态，不能取得可执行文件路径，推荐页会如实显示，不做猜测。

## 9. 复现方式

```bash
# 构建与测试
dotnet build OutOpen.sln
dotnet test OutOpen.sln

# 查看本机可接管的目录
dotnet run --project src/OutOpen.Cli -- sources

# 不改配置，只诊断一个文件
dotnet run --project src/OutOpen.Cli -- check "C:\path\to\file.pdf"

# 启动界面（默认最小化到托盘）
dotnet run --project src/OutOpen.App
```

复现端到端接管：在「来源应用」确认微信/QQ 已启用，向本机实际监听目录投放一个受支持的文档，等待数秒，观察事件页或 `%LOCALAPPDATA%\OutOpen\logs` 日志。

## 10. 0.2.2：启动/登录同步不再误开历史文件

**现象与根因**：安装 0.2.1 后，微信/QQ 登录时客户端会把离线期间收到、尚未下载的附件补下载到其接收目录（或 QQ 的系统「下载」目录）。这些文件在落盘瞬间拥有全新的写入时间，OutOpen 的文件夹监听无法与刚收到的新文件区分；同时 0.2.0 引入的「新增监听目录自动补扫最近 30 分钟」「保存来源设置/启动自动扫描最近 10 分钟」还会主动把已有历史文件再次送进打开流水线。2026-12-27 00:10 的日志中，6 个微信积压文件在 00:10:27–00:10:39 集中落盘，OutOpen 于 00:10:33 起在数秒内全部自动打开；2026-12-29 17:42 又在微信登录后自动打开了离线 PDF。OutOpen 不执行下载，问题来自把「登录同步落盘」误判为实时到达。

**修复措施**：

1. 新增 `Adapters/SourceLaunchGuard`：外部读取微信/QQ 会话主进程（不含 QQEX 等预览辅助进程）的启动时间，在保护窗口内让 `FolderWatchAdapter` 跳过自动派发，并让 `QqPreviewInterceptor` 不拦截在线预览；保护默认 180 秒，`settings.loginCatchUpGuardSeconds` 允许 0–600，探测失败放行，手动打开与显式扫描不受影响。
2. 移除运行中新增监听目录后的自动补扫；`ReloadFromDisk` 新增目录只建立监听，不补扫旧文件。默认关闭的 `scanExistingFilesOnStart`（启动时扫描）仅保留为用户在配置中显式开启的行为；手动 `outopen scan [分钟]` 与概览页手动扫描仍保留。
3. 回归测试覆盖：保护窗口内/外、关闭保护、无会话进程来源、探测失败放行、未来时间容错、排除预览辅助进程、保护期内目录文件不派发而窗口结束后照常派发、新增目录不补扫、QQ 预览保护期不拦截，以及旧配置缺省值/负值裁剪。全部 130 项测试中 129 项通过；唯一失败为既有 `InstanceChannel` 命名管道测试，因受限测试环境无法建立 `CurrentUserOnly` 管道（`Assert.True(sent)`），与本次改动无关。

**边界**：无法从文件本身可靠获知离线消息的原始接收时间，因此采用按客户端会话启动时间的保护窗口；若离线补下载持续超过 180 秒，可将 `loginCatchUpGuardSeconds` 调大（最多 600）。保护窗口内真正实时到达的新文件也不会自动打开，可在保护期后手动打开。该保护按会话主进程启动时间判断：若微信/QQ 主进程在退登后持续驻留、仅在同一进程内重新登录且没有重启进程，则不会重新进入保护窗口；这类登录方式需要结合手动打开或关闭自动打开策略。

**构建与交付物验证（2026-12-29）**：

1. 使用 .NET SDK 10.0.405 重建 `Release`，核心库/测试工程 0 警告 0 错误；`TOTAL=130 PASSED=129 FAILED=1`，唯一失败仍为上述既有 `CurrentUserOnly` 命名管道环境用例（`Assert.True(sent)`）。
2. 使用改名后的真实外部进程（临时 `QQ.exe`）对发布版 `OutOpen.Core.dll` 的 `SourceLaunchGuard(180s)` 做烟测：`REAL_PROCESS_PROBE_DETECTED=True`、`AFTER_WINDOW_RELEASED=True`、`ZERO_WINDOW_DISABLED=True`、`SOURCE_WITHOUT_SESSION_MARKERS_NOT_GUARDED=True`，退出码 0。
3. 发布 GUI/CLI（win-x64、非自包含）并通过 `scripts/verify-packaging.ps1`；GUI 与 CLI 的 `ProductVersion=0.2.2+83e2ac451381f4433c0a294b81d05e7eef3ca299`、`FileVersion=0.2.2.0`，`outopen.exe --help` 退出码 0。
4. 使用 Inno Setup 6.7.4 编译 `installer/OutOpen.iss` 成功（exit 0），生成 `dist/OutOpen-0.2.2-setup.exe`（2,630,911 字节，未代码签名）。在受限沙箱中做静默隔离安装烟测：所有 `[Files]` 文件均成功解包到临时目标目录，随后因沙箱禁止写入开始菜单快捷方式及 `HKCU\...\Uninstall` 注册表项（错误代码 5 / 0x80070005）触发安装器自动回滚，因此本环境未完成快捷方式、卸载注册表项的端到端安装/卸载验证；普通桌面环境仍需人工复核一次安装与卸载流程。

**维护者审计复核（2026-12-29）**：在本机复跑 Release 测试 130/130 通过（InstanceChannel 在当前环境可正常建立命名管道，作者环境中的 1 项失败不可复现）。复核发现并修复两点：① installer/OutOpen.iss 丢失 UTF-8 BOM，Inno Setup 会把中文文案按 ANSI 解码（最小复现：无 BOM 的 AppName=附加选项测试 编译安装后卸载项显示为 ??????）；已恢复 BOM。② QQ/微信的 Electron/Chromium 子进程（--type=renderer/gpu-process/utility）与主进程同名且启动更晚，原实现把任一子进程启动时间都视为登录窗口起点，子进程按需重建会重新拉长 180 秒保护并误伤实时新文件；现只取同名进程中最早启动者（会话主进程）。新增两项测试（晚启动子进程不延长窗口、主进程仍保护），合计 132 项。
