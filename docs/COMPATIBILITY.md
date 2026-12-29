# 兼容性说明

本文件记录 OutOpen 0.2.2 在操作系统、来源应用、文件类型和查看器推荐上的支持边界。表中「本机验证」指在 Windows 10 19045 上实际执行过的检查；「未验证」不等于不支持，而是没有拿到真实样本。

## 操作系统

| 系统 | 状态 | 说明 |
| --- | --- | --- |
| Windows 11（x64） | 目标 | 计划书目标平台；使用 Win32 Shell API 与 WPF，无版本专属依赖 |
| Windows 10 1809+（x64） | 已实测 | 本机 19045.6466 完成构建、单元测试与微信目录端到端接管 |
| Windows 10 ARM64 | 未验证 | 需用 `win-arm64` RID 重新发布；Shell 启动逻辑不依赖架构 |
| Windows 7/8.1 | 不支持 | .NET 10 与 WPF 运行时不再支持 |

其他兼容性事实：

- 进程为 `asInvoker`，不需要管理员权限；安装包按当前用户安装。
- 高 DPI：manifest 声明 PerMonitorV2。
- 长路径：manifest 开启 `longPathAware`，校验层也允许超过 260 字符的路径（上限 30000）。
- 不写入 `HKCU/HKLM` 的文件关联键；只读关联信息，另写一个 HKCU 自启项（用户显式开启时）。
- **QQ 单击文件 → 腾讯文档预览**（0.2.1 新增）：QQ NT 的 `QQEX.exe`（`--exApp=QQEXDOC`）弹出 `Chrome_WidgetWin_1` 窗口、标题为文件名时，OutOpen 用文件名在本地找同名文件并关闭预览窗口，改走本地规则；找不到本地文件则保留 QQ 预览。纯窗口级外部检测，不注入进程。

## 来源应用

| 应用 | 默认 | 监听路径模板 | 本机验证 |
| --- | --- | --- | --- |
| 微信 PC 版（微信 3.x） | 启用 | `%USERPROFILE%\Documents\WeChat Files\*\FileStorage\File` | **已实测**（目录存在，真实文件落盘后自动打开） |
| 微信 PC 版（微信 4.x 布局） | 启用 | `%USERPROFILE%\Documents\xwechat_files\*\msg\file` | 未验证（本机无此目录） |
| QQ PC 版（NT） | 启用 | `%USERPROFILE%\Documents\Tencent Files\*\nt_qq\nt_data\File`、`...\FileRecv` + 系统「下载」文件夹（`WatchDownloadsFolder`，默认开） | **已实测**（2026-12-26：QQ 更新后文件落在系统下载目录，OutOpen 监听该目录并外部打开） |
| 钉钉 | 关闭 | 用户补充目录 | 未安装 |
| 百度网盘 | 关闭 | `Documents\BaiduNetdiskDownload`、`%USERPROFILE%\BaiduNetdiskDownload` 等 | 未安装（路径为常见默认值） |
| 阿里云盘 | 关闭 | `Documents\阿里云盘`、`Documents\AliyunDrive` | 未安装（路径为常见默认值） |
| 夸克网盘 | 关闭 | `Documents\夸克网盘`、`Documents\Quark` | 未安装（路径为常见默认值） |
| 115 网盘 | 关闭 | `Documents\115网盘`、`Downloads\115网盘` | 未安装（路径为常见默认值） |
| 腾讯微云 | 关闭 | `Documents\腾讯微云`、`Documents\Weiyun` | 未安装（路径为常见默认值） |
| 坚果云 | 关闭 | `%USERPROFILE%\Nutstore Files` 等 | 未安装（同步盘，默认关闭） |
| OneDrive | 关闭 | `%USERPROFILE%\OneDrive`、`OneDrive - *` | 默认关闭，避免接管全部同步文件 |
| Telegram Desktop | 关闭 | 标记为不支持自动识别 | 未安装 |

说明：

- 每个应用的「监听目录」= 内置模板 + 用户在界面「添加下载目录」写进 `extraFolders` 的自定义路径 + （应用支持时）系统「下载」文件夹；解析后只保留真实存在的目录。
- 系统「下载」文件夹通过 `SHGetKnownFolderPath(FOLDERID_Downloads)` 取得，用户把「下载」移到别的盘也能跟上；QQ 默认监听它（`WatchesSystemDownloads=true`），可在来源设置里单独关掉；0.1.x 的旧配置升级到 0.2.0 时自动迁移为开启。
- 运行中保存来源设置若新增了监听目录，只会为该目录建立监听，不再自动补扫或自动打开已有文件；需要补开时用 `outopen scan [分钟]` 或概览页「扫描最近的文件」手动重扫。
- 微信/QQ 会话主进程（`WeChat`/`Weixin`、`QQ`/`QQNT`）启动后的同步保护窗口内（默认 180 秒，`settings.loginCatchUpGuardSeconds` 可配 0–600），OutOpen 跳过文件夹落盘与 QQ 在线预览的自动打开，避免把登录后补下载的历史附件误开；手动打开和显式扫描不受影响。主进程启动时间探测失败时放行，不影响正常接管。
- 监听目录之外的文件（例如自己发出的文件）可通过资源管理器右键「用 OutOpen 打开」或 `outopen open <文件>` 交给 OutOpen 处理；这不等于拦截所有双击。
- 网盘类应用默认关闭：它们的下载目录可在各自设置里修改，安装后请打开「来源应用」页确认目录，必要时点「添加下载目录」。
- 下载中的中间文件（`.downloading`、`.baiduyun.uploading.cfg`、`.part`、`.tmp` 等）会被文件名规则直接跳过，不会打开半成品。
- 排除目录（如 `Temp`、`Cache`、`Thumb`、`Image`、`avatar`、`Emoji`、`.thumbnails`）不会触发。
- 应用升级可能改变缓存布局；找不到目录时界面显示「未找到」，不会把进程运行误报成「已接管」。
- 点击应用内部预览不会经过 OutOpen（详见 `ARCHITECTURE.md` 的边界说明）。

## 文件类型

| 扩展名 | 类型 | 类别 | MIME | 默认动作 |
| --- | --- | --- | --- | --- |
| `.pdf` | PDF 文档 | Document | `application/pdf` | 外部打开 |
| `.doc` / `.docx` | Word 文档 | Document | `application/msword` / OOXML | 外部打开 |
| `.xls` / `.xlsx` | Excel 表格 | Spreadsheet | `application/vnd.ms-excel` / OOXML | 外部打开 |
| `.ppt` / `.pptx` | PowerPoint 演示 | Presentation | `application/vnd.ms-powerpoint` / OOXML | 外部打开 |
| `.txt` | 纯文本 | Text | `text/plain` | 外部打开 |
| `.md` / `.markdown` | Markdown | Text | `text/markdown` | 外部打开 |
| `.csv` | CSV 表格 | Spreadsheet | `text/csv` | 外部打开 |
| `.jpg` / `.jpeg` | JPEG 图片 | Image | `image/jpeg` | 不接管 |
| `.png` | PNG 图片 | Image | `image/png` | 不接管 |
| `.gif` | GIF 图片 | Image | `image/gif` | 不接管 |
| `.zip` | ZIP 压缩包 | Archive | `application/zip` | 外部打开（zip 会校验尾部目录记录） |
| `.7z` | 7-Zip 压缩包 | Archive | `application/x-7z-compressed` | 外部打开（上限默认 8 GB） |
| `.rar` | RAR 压缩包 | Archive | `application/vnd.rar` | 外部打开（上限默认 8 GB） |

签名识别覆盖：PDF（`%PDF`）、ZIP/OOXML（`PK\x03\x04`）、OLE（`D0CF11E0A1B11AE1`）、RAR（`Rar!\x1A\x07`）、7Z（`37 7A BC AF 27 1C`）、JPEG（`FF D8 FF`）、PNG（`89 50 4E 47 0D 0A 1A 0A`）、GIF（`GIF87a/GIF89a`）。

开启「要求文件签名与扩展名一致」后，签名不匹配的文件会被 `ValidationFailed` 拦下；不开启时只记录不一致，不阻断（这样 `.md` 等纯文本格式不会因为无签名被误伤）。

## 查看器推荐库

核验日期 2026-12-26（官方页面 HTTP 200）。推荐原则：**免费、开源优先**，第一项恒为「★ 首选推荐」，与系统是否已有关联无关。推荐只提供入口，不自动下载、不静默安装、不修改默认关联。旧版 v1 推荐库文件（`viewer-catalog.json`）升级后会被 v2 整体替换。

| 扩展名 | 首选（开源/免费） | 备选（同免费档） |
| --- | --- | --- |
| `.pdf` | SumatraPDF（GPL-3.0） | PDFgear（免费）、Microsoft Edge |
| `.doc` `.docx` `.xls` `.xlsx` `.ppt` `.pptx` | LibreOffice（MPL-2.0） | ONLYOFFICE Desktop（AGPL-3.0，个人使用免费） |
| `.md` `.markdown` | MarkText（MIT） | Obsidian（个人使用免费）、Zettlr（GPL-3.0）、VS Code（MIT） |
| `.txt` `.csv` | Notepad++（GPL-3.0） | VS Code（MIT） |
| `.zip` `.7z` `.rar` | 7-Zip（LGPL-2.1） | NanaZip（MIT）、PeaZip（LGPL-3.0） |
| `.jpg` `.jpeg` `.png` `.gif` | ImageGlass（GPL-3.0） | Windows 照片（系统自带） |

已从推荐库移除：Adobe Acrobat Reader、WPS Office、WinRAR、MaxInk（订阅制或闭源收费/口碑不足）。每条推荐的官方入口见 `src/OutOpen.Core/Viewers/ViewerCatalog.cs`。

## 检测得到的查看器状态

| 状态 | 含义 | 界面行为 |
| --- | --- | --- |
| `Available` | 关联程序存在且可用 | 显示「系统已有关联程序」，推荐作为备选 |
| `NoAssociation` | 无关联，或指向 `OpenWith.exe` | 显示「没有可用查看器」，Primary 推荐置顶 |
| `Broken` | 关联的程序路径已不存在 | 显示「默认程序失效」，给出推荐 |
| `PackagedApplication` | 指向 Store 应用（`\WindowsApps\` / `ApplicationFrameHost.exe`） | 如实显示，无法取得 exe 路径 |
| `Error` | 其它 HRESULT | 显示错误信息，仍给推荐 |

## 日志与隐私

- 日志按天写到 `%LOCALAPPDATA%\OutOpen\logs\outopen-YYYYMMDD.log`，默认保留 14 天。
- 路径脱敏：`%USERPROFILE%` 前缀替换、`wxid_*` → `wxid_***`、连续 5 位以上数字 → `***`。
- 无网络请求、无遥测；文件名只写本机日志。
