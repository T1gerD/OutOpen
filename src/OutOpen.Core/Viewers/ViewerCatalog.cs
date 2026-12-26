using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace OutOpen.Core.Viewers;

/// <summary>推荐库中的软件条目。</summary>
public sealed class ViewerCatalogEntry
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>适用扩展名（小写，含点号）。</summary>
    public List<string> Extensions { get; set; } = [];

    public string Purpose { get; set; } = string.Empty;

    /// <summary>官方产品页（优先展示）。</summary>
    public string OfficialUrl { get; set; } = string.Empty;

    /// <summary>官方下载页；没有单独下载页时为空。</summary>
    public string? DownloadUrl { get; set; }

    /// <summary>来源说明，例如 "官方产品页"。</summary>
    public string? SourceNote { get; set; }

    /// <summary>链接最后核验日期（yyyy-MM-dd）。</summary>
    public string VerifiedAt { get; set; } = string.Empty;

    /// <summary>数值越小越优先。</summary>
    public int Priority { get; set; } = 50;

    /// <summary>许可证与收费说明，例如 "GPL-3.0 · 开源免费"。</summary>
    public string? License { get; set; }

    public bool Enabled { get; set; } = true;

    public ViewerRecommendation ToRecommendation() => new(
        Id,
        Name,
        Purpose,
        OfficialUrl,
        DownloadUrl,
        VerifiedAt,
        SourceNote,
        Priority,
        Extensions,
        License);

    public bool Supports(string extension) =>
        Extensions.Any(e => string.Equals(e, extension, StringComparison.OrdinalIgnoreCase));
}

/// <summary>本地查看器推荐库（JSON）。</summary>
public sealed class ViewerCatalog
{
    public int Version { get; set; } = 2;

    public string VerifiedAt { get; set; } = "2026-12-26";

    public List<ViewerCatalogEntry> Entries { get; set; } = [];

    public IReadOnlyList<ViewerCatalogEntry> ForExtension(string extension)
    {
        var normalized = extension.StartsWith('.') ? extension.ToLowerInvariant() : "." + extension.ToLowerInvariant();

        return Entries
            .Where(e => e.Enabled && e.Supports(normalized))
            .OrderBy(e => e.Priority)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// 内置推荐库（v2，2026-12-26）。排序原则：先免费/开源、口碑好的，再考虑系统自带或其他免费替代；
    /// 不收录订阅制或必须付费激活的软件。
    /// </summary>
    public static ViewerCatalog CreateDefault()
    {
        const string verified = "2026-12-26";
        const string official = "官方产品页";

        return new ViewerCatalog
        {
            Version = 2,
            VerifiedAt = verified,
            Entries =
            [
                new ViewerCatalogEntry
                {
                    Id = "sumatrapdf",
                    Name = "SumatraPDF",
                    Extensions = [".pdf"],
                    Purpose = "启动最快的 PDF 阅读器之一，体积只有几 MB，也支持 EPUB/MOBI/CBZ。",
                    OfficialUrl = "https://www.sumatrapdfreader.org/download-free-pdf-viewer",
                    SourceNote = official,
                    License = "GPL-3.0 · 开源免费",
                    VerifiedAt = verified,
                    Priority = 10
                },
                new ViewerCatalogEntry
                {
                    Id = "pdfgear",
                    Name = "PDFgear",
                    Extensions = [".pdf"],
                    Purpose = "完全免费的 PDF 阅读与编辑工具（阅读、批注、转换、签名），个人和商用都免费。",
                    OfficialUrl = "https://www.pdfgear.com/",
                    SourceNote = official,
                    License = "专有 · 个人与商用均免费",
                    VerifiedAt = verified,
                    Priority = 20
                },
                new ViewerCatalogEntry
                {
                    Id = "libreoffice",
                    Name = "LibreOffice",
                    Extensions = [".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods", ".odp"],
                    Purpose = "最成熟的开源办公套件，完整兼容 Word / Excel / PowerPoint 格式，完全免费。",
                    OfficialUrl = "https://www.libreoffice.org/download/download-libreoffice/",
                    SourceNote = official,
                    License = "MPL-2.0 · 开源免费",
                    VerifiedAt = verified,
                    Priority = 10
                },
                new ViewerCatalogEntry
                {
                    Id = "onlyoffice-desktop",
                    Name = "ONLYOFFICE Desktop Editors",
                    Extensions = [".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods", ".odp"],
                    Purpose = "界面接近 Office 的免费桌面办公套件，对 docx/xlsx/pptx 兼容性好。",
                    OfficialUrl = "https://www.onlyoffice.com/download-desktop.aspx",
                    SourceNote = official,
                    License = "AGPL-3.0 · 社区版免费开源",
                    VerifiedAt = verified,
                    Priority = 20
                },
                new ViewerCatalogEntry
                {
                    Id = "marktext",
                    Name = "MarkText",
                    Extensions = [".md", ".markdown"],
                    Purpose = "简洁的所见即所得 Markdown 编辑器，支持表格、图表与导出 PDF/HTML。",
                    OfficialUrl = "https://github.com/marktext/marktext",
                    DownloadUrl = "https://github.com/marktext/marktext/releases/latest",
                    SourceNote = official + "（开源）",
                    License = "MIT · 开源免费",
                    VerifiedAt = verified,
                    Priority = 10
                },
                new ViewerCatalogEntry
                {
                    Id = "obsidian",
                    Name = "Obsidian",
                    Extensions = [".md", ".markdown"],
                    Purpose = "本地 Markdown 笔记工具，阅读与双链体验出色；个人使用免费。",
                    OfficialUrl = "https://obsidian.md/download",
                    SourceNote = official,
                    License = "专有 · 个人免费，非开源",
                    VerifiedAt = verified,
                    Priority = 20
                },
                new ViewerCatalogEntry
                {
                    Id = "zettlr",
                    Name = "Zettlr",
                    Extensions = [".md", ".markdown"],
                    Purpose = "面向写作与学术场景的开源 Markdown 编辑器，支持 LaTeX 与引用管理。",
                    OfficialUrl = "https://www.zettlr.com/download",
                    SourceNote = official + "（开源）",
                    License = "GPL-3.0 · 开源免费",
                    VerifiedAt = verified,
                    Priority = 30
                },
                new ViewerCatalogEntry
                {
                    Id = "7zip",
                    Name = "7-Zip",
                    Extensions = [".zip", ".7z", ".rar"],
                    Purpose = "经典开源压缩包管理器，体积小、无广告，支持 ZIP / 7z / RAR 解压。",
                    OfficialUrl = "https://www.7-zip.org/download.html",
                    SourceNote = official,
                    License = "LGPL-2.1 · 开源免费",
                    VerifiedAt = verified,
                    Priority = 10
                },
                new ViewerCatalogEntry
                {
                    Id = "nanazip",
                    Name = "NanaZip",
                    Extensions = [".zip", ".7z", ".rar"],
                    Purpose = "基于 7-Zip 内核的现代开源压缩工具，深度集成 Windows 11 右键菜单。",
                    OfficialUrl = "https://github.com/M2Team/NanaZip",
                    DownloadUrl = "https://github.com/M2Team/NanaZip/releases/latest",
                    SourceNote = official + "（开源）",
                    License = "MIT · 开源免费",
                    VerifiedAt = verified,
                    Priority = 20
                },
                new ViewerCatalogEntry
                {
                    Id = "peazip",
                    Name = "PeaZip",
                    Extensions = [".zip", ".7z", ".rar", ".tar"],
                    Purpose = "支持 200 多种格式的开源压缩包管理器，界面友好。",
                    OfficialUrl = "https://peazip.github.io/",
                    SourceNote = official,
                    License = "LGPL-3.0 · 开源免费",
                    VerifiedAt = verified,
                    Priority = 30
                },
                new ViewerCatalogEntry
                {
                    Id = "imageglass",
                    Name = "ImageGlass",
                    Extensions = [".jpg", ".jpeg", ".png", ".gif"],
                    Purpose = "轻量开源图片查看器，支持 WebP/GIF/SVG/HEIC 等格式。",
                    OfficialUrl = "https://imageglass.org/download",
                    SourceNote = official,
                    License = "GPL-3.0 · 开源免费",
                    VerifiedAt = verified,
                    Priority = 10
                },
                new ViewerCatalogEntry
                {
                    Id = "windows-photos",
                    Name = "Windows 照片",
                    Extensions = [".jpg", ".jpeg", ".png", ".gif"],
                    Purpose = "系统自带的图片查看器，无需安装；不支持 WebP/HEIC 以外的部分格式。",
                    OfficialUrl = "https://apps.microsoft.com/detail/9wzdncrfjbh4",
                    SourceNote = "Microsoft Store 官方页面",
                    License = "系统自带 · 免费",
                    VerifiedAt = verified,
                    Priority = 20
                },
                new ViewerCatalogEntry
                {
                    Id = "notepad-plus-plus",
                    Name = "Notepad++",
                    Extensions = [".txt", ".md", ".csv"],
                    Purpose = "Windows 上口碑最好的免费文本编辑器之一，启动快、支持列编辑与宏。",
                    OfficialUrl = "https://notepad-plus-plus.org/downloads/",
                    SourceNote = official + "（开源）",
                    License = "GPL-3.0 · 开源免费",
                    VerifiedAt = verified,
                    Priority = 10
                },
                new ViewerCatalogEntry
                {
                    Id = "vscode",
                    Name = "Visual Studio Code",
                    Extensions = [".md", ".markdown", ".txt", ".json", ".csv"],
                    Purpose = "免费编辑器，内置 Markdown 预览，适合技术文档与代码文件。",
                    OfficialUrl = "https://code.visualstudio.com/Download",
                    SourceNote = official,
                    License = "MIT · 免费（Microsoft 品牌版）",
                    VerifiedAt = verified,
                    Priority = 20
                }
            ]
        };
    }
}

/// <summary>推荐库 JSON 读写：默认生成到 %LOCALAPPDATA%\OutOpen\viewer-catalog.json，用户可直接编辑。</summary>
public sealed class ViewerCatalogStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string _path;

    public ViewerCatalogStore(string baseDirectory)
    {
        _path = Path.Combine(baseDirectory, "viewer-catalog.json");
    }

    public string CatalogPath => _path;

    public ViewerCatalog LoadOrCreate()
    {
        if (!File.Exists(_path))
        {
            var created = ViewerCatalog.CreateDefault();
            Save(created);
            return created;
        }

        try
        {
            var json = File.ReadAllText(_path);
            var catalog = JsonSerializer.Deserialize<ViewerCatalog>(json, SerializerOptions);
            if (catalog is null || catalog.Entries.Count == 0)
            {
                return ViewerCatalog.CreateDefault();
            }

            if (catalog.Version < ViewerCatalog.CreateDefault().Version)
            {
                // 旧版推荐库包含订阅制/不一定免费的软件，升级后整体替换为新的免费开源优先清单。
                var upgraded = ViewerCatalog.CreateDefault();
                Save(upgraded);
                return upgraded;
            }

            return catalog;
        }
        catch (Exception)
        {
            return ViewerCatalog.CreateDefault();
        }
    }

    public void Save(ViewerCatalog catalog)
    {
        var directory = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(catalog, SerializerOptions);
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, _path, overwrite: true);
    }
}
