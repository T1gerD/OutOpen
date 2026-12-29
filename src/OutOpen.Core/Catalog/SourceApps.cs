namespace OutOpen.Core.Catalog;

/// <summary>来源应用定义：进程名、默认监听目录与验证状态。</summary>
/// <param name="Id">稳定 id（写入配置）。</param>
/// <param name="DisplayName">界面显示名。</param>
/// <param name="Priority">产品优先级 P0/P1/P2。</param>
/// <param name="ProcessNames">用于判断应用是否在运行。</param>
/// <param name="WatchRoots">默认监听目录模板，支持 %ENV% 与 * 通配。</param>
/// <param name="ExcludedSegments">命中这些路径片段的文件会跳过（缩略图、缓存等）。</param>
/// <param name="Notes">兼容性说明。</param>
/// <param name="EnabledByDefault">默认是否开启接管。</param>
/// <param name="VerificationStatus">本机/文档验证状态。</param>
/// <param name="WatchesSystemDownloads">是否监听 Windows 的系统「下载」文件夹（新版 QQ / Telegram 默认保存位置）。</param>
/// <param name="SessionProcessNames">仅代表一次用户会话的主进程名；用于识别启动/登录后的同步窗口，不包含预览、子进程等辅助进程。</param>
public sealed record SourceAppDefinition(
    string Id,
    string DisplayName,
    string Priority,
    IReadOnlyList<string> ProcessNames,
    IReadOnlyList<string> WatchRoots,
    IReadOnlyList<string> ExcludedSegments,
    string Notes,
    bool EnabledByDefault,
    string VerificationStatus,
    bool WatchesSystemDownloads = false,
    IReadOnlyList<string>? SessionProcessNames = null);

/// <summary>目标应用清单（与产品计划书 2.2 对应）。</summary>
public static class SourceApps
{
    public static IReadOnlyList<SourceAppDefinition> All { get; } =
    [
        new(
            "wechat",
            "微信 PC 版",
            "P0",
            ["WeChat", "Weixin", "WeChatAppEx"],
            [
                @"%USERPROFILE%\Documents\WeChat Files\*\FileStorage\File",
                @"%USERPROFILE%\Documents\xwechat_files\*\msg\file"
            ],
            ["\\Temp\\", "\\Cache\\", "\\Thumb\\", "\\Image\\"],
            "监听微信接收文件目录；文件落盘并稳定后交给外部程序。不修改微信本体，不注入进程。",
            true,
            "本机已验证目录结构（WeChat Files\\<wxid>\\FileStorage\\File），点击级拦截未验证",
            SessionProcessNames: ["WeChat", "Weixin"]),

        new(
            "qq",
            "QQ PC 版（NT）",
            "P0",
            ["QQ", "QQNT"],
            [
                @"%USERPROFILE%\Documents\Tencent Files\*\nt_qq\nt_data\File",
                @"%USERPROFILE%\Documents\Tencent Files\*\FileRecv"
            ],
            ["\\Thumb\\", "\\nt_temp\\", "\\Cache\\", "\\Emoji\\", "\\avatar\\", "\\dataline\\", ".thumb", ".tmp"],
            "监听 QQ NT 文件缓存目录，以及新版 QQ 默认保存文件的系统「下载」文件夹；可在来源页关闭或追加目录。",
            true,
            "本机已验证 nt_qq\\nt_data\\File 目录存在；新版 QQ 把接收文件保存到系统「下载」文件夹（2026-12-26 反馈）",
            true,
            SessionProcessNames: ["QQ", "QQNT"]),

        new(
            "dingtalk",
            "钉钉",
            "P1",
            ["DingTalk"],
            [@"%USERPROFILE%\Documents\DingTalk\*"],
            ["\\Image\\", "\\Emotion\\", "\\Cache\\", "\\temp\\"],
            "钉钉文件目录因版本和账号差异较大，默认关闭；确认目录后可在配置中开启并补充路径。",
            false,
            "未验证"),

        new(
            "baidunetdisk",
            "百度网盘",
            "P1",
            ["BaiduNetdisk", "BaiduNetdiskHost"],
            [
                @"%USERPROFILE%\Documents\BaiduNetdiskDownload",
                @"%USERPROFILE%\BaiduNetdiskDownload",
                @"%USERPROFILE%\Downloads\BaiduNetdiskDownload"
            ],
            [
                "\\.thumbnails\\",
                ".baiduyun.uploading", ".baiduyun.uploading.cfg", ".downloading", ".part", ".tmp", ".pd"
            ],
            "百度网盘的下载目录可在 设置→传输 里修改；这里覆盖常见默认位置，自定义目录请点「添加目录」。网盘内预览无法接管。",
            false,
            "本机未安装百度网盘，路径为常见默认值，未验证"),

        new(
            "aliyundrive",
            "阿里云盘",
            "P1",
            ["aDrive", "AliyunDrive"],
            [
                @"%USERPROFILE%\Documents\阿里云盘",
                @"%USERPROFILE%\Documents\AliyunDrive",
                @"%USERPROFILE%\阿里云盘"
            ],
            [".downloading", ".blob", ".tmp", "\\cache\\", "\\.thumbnails\\"],
            "阿里云盘新版默认下载到「文档\\阿里云盘」，旧版是「文档\\AliyunDrive」；自定义目录请点「添加目录」。",
            false,
            "本机未安装阿里云盘，路径为常见默认值，未验证"),

        new(
            "quark",
            "夸克网盘",
            "P1",
            ["QuarkCloudDrive", "QuarkPC"],
            [
                @"%USERPROFILE%\Documents\夸克网盘",
                @"%USERPROFILE%\Documents\Quark",
                @"%USERPROFILE%\Downloads\夸克网盘"
            ],
            [".downloading", ".part", ".tmp", "\\.thumbnails\\", "\\cache\\"],
            "夸克网盘的下载目录可在客户端设置中查看；这里覆盖常见默认位置，自定义目录请点「添加目录」。",
            false,
            "本机未安装夸克网盘，路径为常见默认值，未验证"),

        new(
            "pan115",
            "115 网盘",
            "P1",
            ["115", "115Chrome", "115pc"],
            [
                @"%USERPROFILE%\Documents\115网盘",
                @"%USERPROFILE%\Downloads\115网盘"
            ],
            [".downloading", ".part", ".tmp"],
            "115 按文件夹下载会落到指定目录，单文件默认落到「下载」；把实际目录点「添加目录」加进来即可。",
            false,
            "本机未安装 115 网盘，路径为常见默认值，未验证"),

        new(
            "weiyun",
            "腾讯微云",
            "P1",
            ["Weiyun", "WYClient"],
            [
                @"%USERPROFILE%\Documents\腾讯微云",
                @"%USERPROFILE%\Documents\Weiyun"
            ],
            [".downloading", ".tmp", "\\.thumbnails\\"],
            "微云的下载位置可在 设置→常规→下载位置 查看；自定义目录请点「添加目录」。",
            false,
            "本机未安装腾讯微云，路径为常见默认值，未验证"),

        new(
            "nutstore",
            "坚果云",
            "P2",
            ["Nutstore", "NutstoreClient"],
            [
                @"%USERPROFILE%\Nutstore Files",
                @"%USERPROFILE%\Nutstore",
                @"%USERPROFILE%\Documents\Nutstore"
            ],
            ["\\.nutstore\\", "\\node_modules\\", "\\.git\\"],
            "坚果云是双向同步盘，开启后同步目录里的新文件都会触发接管，请确认后再开。",
            false,
            "本机未安装坚果云，路径为常见默认值，未验证"),

        new(
            "onedrive",
            "OneDrive",
            "P2",
            ["OneDrive", "OneDrive.Sync.Service"],
            [
                @"%USERPROFILE%\OneDrive",
                @"%USERPROFILE%\OneDrive - *"
            ],
            ["\\.git\\", "\\node_modules\\", "\\.tmp\\", ".downloading"],
            "OneDrive 本地同步目录包含全部云文件，开启后会对所有同步文件触发接管，请谨慎。",
            false,
            "本机未配置 OneDrive，路径为常见默认值，未验证"),

        new(
            "telegram",
            "Telegram Desktop",
            "P2",
            [],
            [],
            [],
            "Telegram 默认把文件下载到系统「下载」文件夹，没有应用内缓存目录；开启后监听该文件夹。",
            false,
            "按默认下载目录识别，未在真机验证",
            true)
    ];

    public static SourceAppDefinition? Find(string id)
    {
        foreach (var app in All)
        {
            if (string.Equals(app.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return app;
            }
        }

        return null;
    }

    public static SourceAppDefinition Manual { get; } = new(
        "manual",
        "手动 / 拖拽",
        "—",
        [],
        [],
        [],
        "由用户拖拽文件到 OutOpen 窗口或命令行触发。",
        true,
        "可用");
}
