<div align="center">

<img src="assets/outopen-1024.png" width="132" alt="OutOpen" />

# OutOpen

**Open Files Your Way.**

微信、QQ 收到的文件，落盘后用你喜欢的程序打开。

[![CI](https://github.com/T1gerD/OutOpen/actions/workflows/ci.yml/badge.svg)](https://github.com/T1gerD/OutOpen/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/T1gerD/OutOpen?color=2563EB)](https://github.com/T1gerD/OutOpen/releases)
[![License](https://img.shields.io/badge/license-MIT-16A34A)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0F172A)](docs/COMPATIBILITY.md)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com)

[安装包](https://github.com/T1gerD/OutOpen/releases) · [快速开始](#快速开始) · [功能](#功能) · [架构](docs/ARCHITECTURE.md) · [验证记录](docs/VERIFICATION.md) · [兼容性](docs/COMPATIBILITY.md)

</div>

![OutOpen 概览](docs/screenshots/01-overview.png)

---

## 它解决什么问题

在微信或 QQ 里点开一份 PDF、Word 或 Markdown，内置预览往往只能看：不能舒服地编辑、批注、对比，也不能直接复制到自己的工作流里。OutOpen 不修改微信 / QQ 本体，也不注入它们的进程，而是：

1. 监听你在 OutOpen 里启用的应用**接收文件的本地目录**；
2. 等文件大小稳定（默认 2 秒）后才认为是「下载完成」，跳过 `.part`、`.crdownload`、`~$` 等临时文件；
3. 按扩展名识别类型、校验文件签名、去重、套用你的打开规则；
4. 调用 Windows Shell 把文件交给**系统默认程序**，或你指定的程序；
5. 全程写本地日志（路径脱敏），失败时只记录、不阻断原应用。

> Windows 没有通用的官方接口去拦截第三方应用内部的「点击预览」。OutOpen 采用的是**文件夹监听 + 落盘后外部打开**：它对「收到的文件」有效，但**不会**改变你在微信里点击文件时的预览行为。产品文案和 UI 都按这个事实陈述。

## 功能

| | 功能 | 说明 |
| --- | --- | --- |
| 📂 | 来源应用接管 | 微信 PC、QQ NT 默认启用；百度网盘 / 阿里云盘 / 夸克 / 115 / 微云 / 坚果云 / OneDrive / 钉钉可在「来源应用」页启用并添加下载目录 |
| 🔍 | 文件识别与校验 | 17 种扩展名 + MIME + 魔数签名；空文件、临时后缀、被占用、超大文件、签名不符都会被拦下 |
| ⬇️ | 自动识别系统「下载」文件夹 | QQ 更新后把接收文件改存到系统下载目录？OutOpen 默认同时监听它；新增目录只开始监听，不自动补开已有文件；微信/QQ 启动或登录后的同步保护（默认 180 秒）内不自动打开落盘文件 |
| 🖱️ | 右键「用 OutOpen 打开」 | 自己发出、不在监听目录里的本地文件，也可以在资源管理器右键交给 OutOpen 按规则打开（单实例转发） |
| 🧹 | 重复事件去重 | 同一文件在时间窗口内只处理一次（默认 8 秒） |
| ⚙️ | 打开规则 | 每种扩展名可设「外部默认程序 / 指定程序 / 不接管」，可加来源应用限定规则 |
| 🧭 | 查看器推荐 | 免费、开源优先（SumatraPDF / LibreOffice / MarkText / 7-Zip / ImageGlass …），显示许可证与首选标；不自动下载、不静默安装、不改默认关联 |
| 🛡️ | 失败安全回退 | 指定程序不可用时自动回退系统默认程序；打开失败只记录，不影响原应用 |
| 🧺 | 后台与托盘 | 关闭窗口最小化到托盘、暂停/恢复接管、开机自启动（默认关闭，用户勾选才写注册表） |
| 🧾 | 事件与日志 | 界面内事件列表 + `%LOCALAPPDATA%\OutOpen\logs` 按天日志，敏感路径脱敏 |
| ⌨️ | 命令行诊断 | `outopen status / sources / types / check <file> / viewers <ext> / open <file> / scan [分钟] / integration [status\|on\|off] / autostart` |

## 截图

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/33-sources-0.2.0.png?v=0.2.0" alt="来源应用"></td>
    <td width="50%"><img src="docs/screenshots/03-rules.png" alt="文件规则"></td>
  </tr>
  <tr>
    <td><b>来源应用</b>：每个应用一张卡，显示监听目录（QQ 含系统下载目录）与接管状态</td>
    <td><b>文件规则</b>：按类型决定打开方式，也可指定程序</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/34-viewers-0.2.0.png?v=0.2.0" alt="查看器推荐"></td>
    <td width="50%"><img src="docs/screenshots/05-events.png" alt="事件日志"></td>
  </tr>
  <tr>
    <td><b>查看器推荐</b>：免费开源优先，首选置顶并显示许可证</td>
    <td><b>事件日志</b>：每次打开/跳过都有原因</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/07-paused.png" alt="暂停接管"></td>
    <td width="50%"><img src="docs/screenshots/06-settings.png" alt="设置"></td>
  </tr>
  <tr>
    <td><b>暂停接管</b>：暂停期间只记录、不打开</td>
    <td><b>设置</b>：稳定性、去重、大小、日志保留与自启动</td>
  </tr>
</table>

## 快速开始

### 方式一：安装包（推荐）

1. 打开 [Releases](https://github.com/T1gerD/OutOpen/releases) 下载 `OutOpen-0.2.2-setup.exe`；
2. 按安装向导完成安装，在「附加选项」页选择是否**创建桌面快捷方式**、是否**开机自动启动（静默运行在系统托盘）**；
3. 启动 OutOpen，在「来源应用」里确认微信 / QQ 的监听目录，点「保存并应用」；
4. 在微信里接收一个文件，落盘稳定后它会用系统默认程序打开，事件页会留下记录。

安装向导（Inno Setup，按当前用户安装，不需要管理员权限）：

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/20-installer-welcome.png?v=0.2.0" alt="安装向导欢迎页"></td>
    <td width="50%"><img src="docs/screenshots/22-installer-options.png?v=0.2.0" alt="安装向导附加选项"></td>
  </tr>
  <tr>
    <td>欢迎页：品牌图标与版本</td>
    <td>附加选项：桌面快捷方式 / 开机自启动（静默）</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/21-installer-license.png?v=0.2.0" alt="许可协议"></td>
    <td width="50%"><img src="docs/screenshots/23-installer-finish.png?v=0.2.0" alt="完成页"></td>
  </tr>
  <tr>
    <td>MIT 许可协议</td>
    <td>完成页：可直接启动</td>
  </tr>
</table>

> 卸载会删除程序、开始菜单与桌面快捷方式，并清理开机自启动项；**保留** `%LOCALAPPDATA%\OutOpen` 下的配置、日志和查看器推荐库。

### 方式二：源码构建

```powershell
git clone https://github.com/T1gerD/OutOpen.git
cd OutOpen
dotnet restore
dotnet build -c Release
dotnet test
.\scripts\run-app.ps1                         # 启动界面（独立进程，不依赖终端）
dotnet run --project src/OutOpen.Cli -- status # 命令行诊断
```

要求：Windows 10 1809+ / Windows 11，[.NET 10 SDK](https://dotnet.microsoft.com/download)（运行安装包只需要 .NET 10 Desktop Runtime）。

## 使用

### 来源应用

默认只启用微信 PC 与 QQ NT，其余应用默认关闭（避免误接管整盘同步目录）。每个应用会显示本机解析到的监听目录；目录不存在时标记「未就绪」，可手动补充目录。

**QQ 单击文件弹出腾讯文档？** 0.2.1 起，OutOpen 会盯着 QQEX 的腾讯文档预览窗口：窗口标题是 `xxx.docx` 这种文件名时，按文件名找到本地同名文件，命中规则就关掉预览窗口并交给系统默认程序/指定查看器打开，不再用腾讯文档。右键菜单、`outopen open <文件>` 仍可用于打开任意位置的本地文件；可在「设置 → 拦截 QQ 单击文件弹出的腾讯文档预览窗」关掉。

**QQ 的下载目录**：2026 年的 QQ NT 更新后把接收文件放到了系统「下载」文件夹（`%USERPROFILE%\Downloads`）。OutOpen 现在默认让 QQ 同时监听「系统下载」与旧版 QQ 数据目录，两者任一都可关闭；升级到 0.2.0 时旧配置会自动迁移开启。保存来源设置时新增监听目录只会开始监听，不会自动补开目录里已有的文件；需要补开时请显式执行 `outopen scan [分钟]`。

**登录后为什么没有立刻自动打开文件？** 微信/QQ 登录时会把离线期间收到、但尚未下载到本机的附件补下载到监听目录，这些文件的写入时间就是本次登录时间。0.2.2 起，`OutOpen` 会在微信/QQ 会话主进程启动后的保护窗口内跳过文件夹落盘自动打开（默认 180 秒），避免把历史积压误当成实时新文件；QQ 的在线预览窗口拦截也会在保护窗口内让行。保护窗口结束后新落盘的文件照常自动打开；手动右键、`outopen open` 与 `outopen scan` 不受影响。可在「设置 → 启动同步保护（秒）」调整，或先退出 `OutOpen`，再修改 `%LOCALAPPDATA%\OutOpen\config.json` 的 `settings.loginCatchUpGuardSeconds`（范围 0–600；`0` 关闭保护，默认 `180`）。若补下载持续更久，可调大该值。

> 微信 4.x / QQ 不同版本的缓存布局会变化。OutOpen 会列出内置候选路径，但**以你机器上的实际目录为准**；找不到时在 `%LOCALAPPDATA%\OutOpen\config.json` 的 `sources.<id>.extraFolders` 里补一条即可。

### 不在监听目录里的文件

监听目录只能覆盖「接收/下载」这一侧；**你自己发出、放在别的文件夹里的文件**不在其中。对这种情况有两种办法：

1. 在资源管理器里右键文件 → **用 OutOpen 打开**（安装时默认启用，可在「设置」里关掉；只写当前用户 HKCU 注册表）；
2. 命令行：`outopen open "D:\某个\文件.docx"`。

两者都走同一套规则（类型校验、去重、打开方式、失败回退）；如果 OutOpen 已在托盘运行，命令行会把路径通过本地命名管道转给常驻实例处理，自己立即退出，不会出现第二个窗口。

### 打开规则

| 打开方式 | 行为 |
| --- | --- |
| 外部默认程序 | 通过 Windows Shell 调用系统关联程序 |
| 指定程序 | 用你填写的可执行文件打开；启动失败时自动回退默认程序并记录 |
| 不接管 | 只记录事件，不打开 |

### 查看器推荐

推荐列表以 **免费、开源优先** 为第一原则：PDF → SumatraPDF（GPL-3.0），Office → LibreOffice（MPL-2.0），Markdown → MarkText（MIT），压缩包 → 7-Zip（LGPL-2.1），图片 → ImageGlass（GPL-3.0）；备选里可以放「免费但闭源」的工具（如 PDFgear、Obsidian 个人使用免费），但不会推荐 Adobe Acrobat、WPS 会员、WinRAR 这类需要订阅/付费的软件。每条都显示许可证，排在第一的条目带「★ 首选推荐」。无论系统是否已经有关联，首选推荐都会显示；**不会**自动下载、不会静默安装、不会修改你的默认关联。旧版（v1）推荐库在升级后会自动替换为新的 v2 列表。

### 命令行

安装版在 `%LOCALAPPDATA%\Programs\OutOpen\cli\outopen.exe`（开始菜单「OutOpen 命令行」会打开它；`outopen` 与 `OutOpen.exe` 只差大小写，所以分目录放置）。源码构建用 `dotnet run --project src/OutOpen.Cli -- <命令>`。

```text
outopen status            运行状态、目录、来源概况
outopen sources           来源应用与解析出的监听目录
outopen types             支持的类型与默认动作
outopen check <文件>      类型、签名、校验、规则、查看器的完整判断
outopen viewers <扩展名>  当前关联状态与推荐查看器
outopen open <文件>       立即用 OutOpen 的规则打开一个文件（运行中的实例会接管，不会开第二个窗口）
outopen scan [分钟]       重新扫描监听目录里最近 N 分钟内修改过的文件（默认 10）
outopen integration [status|on|off]  资源管理器右键菜单开关
outopen autostart [on|off] 开机自启动开关（写 HKCU Run）
```

## 工作原理

```mermaid
flowchart LR
    A[微信 / QQ 接收目录] -->|FileSystemWatcher| B[FolderWatchAdapter]
    B -->|稳定性校验| C[FileValidationService]
    C --> D[FileTypeDetector]
    D --> E[RulesEngine]
    E -->|不接管| F[记录事件]
    E -->|外部打开| G[DuplicateDetector]
    G --> H[InterceptPipeline]
    H --> I[ShellLauncher]
    I --> J[系统默认程序 / 指定程序]
    H --> K[ViewerAdvisor]
    K --> L[查看器推荐]
```

核心组件（`src/OutOpen.Core`）：

| 组件 | 职责 |
| --- | --- |
| `Detection/FileTypeDetector` | 扩展名 + 前 512 字节魔数签名，识别 17 种类型 |
| `Detection/FileValidationService` | 存在性、大小、临时名、占用、稳定性轮询 |
| `Rules/RulesEngine` | 暂停 / 来源 / 扩展名 / 高级规则的决定顺序 |
| `Rules/DuplicateDetector` | 时间窗口内同一路径只处理一次 |
| `Interop/NativeMethods` + `Launching/ShellLauncher` | `ShellExecuteExW` 调默认程序；指定程序用 `ProcessStartInfo` |
| `Launching/DefaultProgramResolver` | `AssocQueryStringW` 检测关联、失效与商店应用 |
| `Viewers/ViewerAdvisor` | 查看器三态判断、推荐库、稍后/忽略/恢复 |
| `Pipeline/InterceptPipeline` | 把上面这些串成一次完整处理，并做失败回退 |
| `Adapters/FolderWatchAdapter` | 监听来源目录，处理创建/重命名与落盘稳定性 |
| `Hosting/OutOpenHost` | 组合根：配置、适配器、事件、结果与日志生命周期 |

配置写入 `%LOCALAPPDATA%\OutOpen\config.json`，查看器推荐库写入 `%LOCALAPPDATA%\OutOpen\viewer-catalog.json`；损坏的配置会被备份为 `config.invalid-*.json` 并回退默认值，配置写入使用临时文件替换。`settings.loginCatchUpGuardSeconds` 控制微信/QQ 启动或登录同步保护窗口（默认 `180` 秒，允许 `0–600`，`0` 为关闭）。

## 安全与隐私

- **不注入**微信 / QQ / 钉钉等第三方进程，也不修改它们的文件；
- **不修改文件关联**；卸载或退出不会破坏系统关联；
- **不联网**：没有 HTTP 客户端、没有遥测、没有自动更新；
- 主动写入的注册表项只有当前用户范围：`HKCU\Software\Microsoft\Windows\CurrentVersion\Run\OutOpen`（勾选开机自启动时）、`HKCU\Software\Classes\*\shell\OutOpen` 与 `HKCU\Software\Classes\Applications\OutOpen.exe`（右键菜单 / 打开方式，可在设置里关闭）；
- 日志路径做脱敏（`%USERPROFILE%`、`wxid_*`、长数字串），可在设置里调整保留天数。

## 支持范围

**文件类型（17）**：`.pdf` `.doc` `.docx` `.xls` `.xlsx` `.ppt` `.pptx` `.txt` `.md` `.csv` `.jpg` `.jpeg` `.png` `.gif` `.zip` `.7z` `.rar`

**来源应用（本机实测状态）**：

| 应用 | 自动识别 | 状态 |
| --- | --- | --- |
| 微信 PC（3.x / 4.x 候选路径） | ✅ 默认启用 | 本机已验证：文件落盘后外部打开 |
| QQ NT | ✅ 默认启用 | 已解析目录；端到端未逐项回归 |
| 钉钉 | ⚠️ 需手动确认目录 | 目录布局随版本变化，默认关闭 |
| 百度网盘 / 阿里云盘 / 夸克网盘 / 115 网盘 / 腾讯微云 | 📁 常见默认目录 | 默认关闭；在「来源应用」页确认目录，或点「添加下载目录」 |
| 坚果云 / OneDrive | 🔄 同步盘 | 默认关闭；开启后会接管同步目录里的所有新文件 |
| Telegram | ❌ 不支持自动识别 | 需手动指定目录 |

## 常见问题

<details>
<summary><b>为什么我点了微信里的文件，还是在微信里预览？</b></summary>

因为 OutOpen 不做 DLL 注入，也不 Hook 微信的点击事件（Windows 没有通用的官方接口做这件事）。它监听的是**接收文件目录**：文件完整落盘后自动用外部程序打开。点击级接管属于后续路线图，需要逐个应用验证。
</details>

<details>
<summary><b>会不会把我正在下载的文件打开？</b></summary>

默认要求文件大小连续稳定 2 秒才处理，并跳过 `.part` / `.crdownload` / `~$` 等临时文件、0 字节文件、被其他进程独占的文件。稳定性时间和最大文件大小都可以在设置里调整。
</details>

<details>
<summary><b>网盘里的大压缩包，怎么才不会被「在线解压」截胡？</b></summary>

先把压缩包下载到本地（网盘客户端里直接点预览/在线解压是客户端自己的行为，OutOpen 不注入进程，无法拦截点击）。文件落盘后，OutOpen 会按压缩包上限（默认 8 GB）接管，交给系统默认的解压软件打开；如果客户端把文件下到自定义目录，在「来源应用」里点「+ 添加下载目录」补上即可。想彻底不限大小，把「压缩包上限」填 0。
</details>

<details>
<summary><b>我的文件很大，会不会卡住？</b></summary>

大小上限分两档：普通文件默认 512 MB，压缩包（zip／7z／rar）默认 8 GB，都可以在设置里调整，填 **0 表示不限制**。zip 还会额外检查尾部目录记录，缺了它说明还没下载完，只记录、不打开。校验只读文件头和几次 `FileInfo` 快照，不会把整个文件读进内存。
</details>

<details>
<summary><b>卸载会删除我的配置吗？</b></summary>

不会。卸载只删除程序目录、快捷方式和自启动项，`%LOCALAPPDATA%\OutOpen` 保留。想彻底清理时手动删除该目录即可。
</details>

<details>
<summary><b>为什么启动时没有黑色控制台窗口？</b></summary>

`OutOpen.App` 编译为 `WinExe`（Windows GUI 子系统，PE subsystem=2），不是控制台程序；启动时还会主动 `FreeConsole()` 脱离任何继承来的控制台。所以双击 EXE 只出现主窗口，关闭任何终端都不会带走软件本体。日志写入 `%LOCALAPPDATA%\OutOpen\logs\outopen-yyyyMMdd.log`，不依赖控制台输出。

CLI 工具（`outopen.exe`）本来就是控制台程序，安装版放在 `{app}\cli\` 子目录，不会和 GUI 的 `OutOpen.exe` 混在一起。
</details>

<details>
<summary><b>为什么安装向导没有「为所有用户安装」？</b></summary>

OutOpen 按当前用户安装（`%LOCALAPPDATA%\Programs\OutOpen`），不需要管理员权限，也不污染系统级目录；自启动同样只写当前用户的 `HKCU`。
</details>

<details>
<summary><b>QQ 更新后文件下到「下载」文件夹了，为什么之前不接管？</b></summary>

旧版本只监听 QQ 自己的数据目录（`Documents\Tencent Files\...\nt_data\File`）。0.2.0 起，QQ 默认额外监听系统「下载」文件夹（`%USERPROFILE%\Downloads`，通过 Windows 已知文件夹 API 取得，改了位置也能跟上）；升级时旧配置会自动迁移。新增监听目录不会自动补开已有文件；若 QQ 还设置了别的自定义目录，在「来源应用 → QQ」点「+ 添加下载目录」补上，或直接对文件用右键「用 OutOpen 打开」。微信/QQ 启动后的登录同步保护默认 180 秒，可用配置 `settings.loginCatchUpGuardSeconds` 调整（`0` 关闭）。
</details>

<details>
<summary><b>我自己发出去的文件，双击还是用别的程序打开？</b></summary>

OutOpen 不是文件关联工具，不会改你的默认打开方式；监听目录也只覆盖接收/下载的位置。对任意本地文件，用资源管理器右键「用 OutOpen 打开」，或执行 `outopen open <文件>`：它会按 OutOpen 里的类型规则（默认系统关联）打开，并在事件日志留一条记录。注意这只是「把文件交给 OutOpen 处理」，不是拦截所有双击。
</details>

<details>
<summary><b>为什么查看器推荐里没有 Adobe / WPS / WinRAR 了？</b></summary>

因为推荐面向普通用户，第一原则是免费、开源、口碑好：SumatraPDF、LibreOffice、MarkText、7-Zip、ImageGlass 都是各自领域里被广泛使用的免费开源工具。旧版的 Adobe Acrobat Reader、WPS、WinRAR、MaxInk 已从推荐库移除，升级后推荐库会自动更新。
</details>

## 路线图

- [x] Shell 外部打开、文件识别校验、规则引擎
- [x] 微信 / QQ 目录监听、稳定性与去重
- [x] 查看器推荐（含 .md → MaxInk 官方入口）
- [x] 托盘、暂停/恢复、日志、开机自启动
- [x] 安装向导（快捷方式 / 静默自启动选项）
- [ ] 更多来源应用的目录探测与验证
- [ ] 点击级接管的应用级适配（需逐应用验证，不做通用注入）
- [ ] 自动更新与安装包签名

## 开发

```powershell
dotnet build OutOpen.sln -c Release         # 全量构建
dotnet test OutOpen.sln                     # 130 个单元测试
dotnet publish src/OutOpen.App -c Release -r win-x64 --self-contained false -o publish/app
dotnet publish src/OutOpen.Cli -c Release -r win-x64 --self-contained false -o publish/cli
pwsh scripts/verify-packaging.ps1           # 校验 GUI/CLI 子系统与目录布局
iscc installer/OutOpen.iss                  # 生成 dist/OutOpen-0.2.2-setup.exe（Inno Setup 6）
```

> 不要用 `dotnet run --project src/OutOpen.App` 当日常启动方式：它会把 GUI 挂成终端的子进程，终端本身也带控制台窗口。`scripts/run-app.ps1` 在构建后用 `Start-Process` 独立启动 exe。

仓库结构：

```text
src/OutOpen.Core/     核心引擎（检测、校验、规则、启动、查看器、适配器、宿主）
src/OutOpen.App/      WPF 界面 + 托盘 + 单实例
src/OutOpen.Cli/      命令行诊断工具
tests/                 xUnit 单元测试
installer/            Inno Setup 安装脚本（含简体中文语言文件）
docs/                 架构、验证记录、兼容性、截图
assets/               图标与安装向导图
```

更多细节见 [架构说明](docs/ARCHITECTURE.md)、[验证记录](docs/VERIFICATION.md) 与 [兼容性说明](docs/COMPATIBILITY.md)。

## 贡献

欢迎提 Issue 和 PR。改动前请先看 `docs/ARCHITECTURE.md` 的边界约定：权限判断在 Core、失败必须回退、不得注入第三方进程、不得修改文件关联。提交前请确保 `dotnet build` 与 `dotnet test` 全绿。

## 许可证

[MIT](LICENSE) © 2026 T1gerD

<div align="center">
  <sub>OutOpen is not affiliated with Tencent, DingTalk, Baidu, Alibaba, Microsoft or Telegram.</sub>
</div>
