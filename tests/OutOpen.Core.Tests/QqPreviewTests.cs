using System.IO;
using OutOpen.Core.Config;
using OutOpen.Core.Detection;
using OutOpen.Core.Integration;
using OutOpen.Core.Models;
using OutOpen.Core.Rules;

namespace OutOpen.Core.Tests;

public class QqPreviewTests
{
    private readonly RulesEngine _rules = new();

    private static FileTypeInfo Docx() =>
        new(".docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            FileCategory.Document, "Word 文档", "ZIP/OOXML", true, true);

    private static OpenRequest QqRequest() => new()
    {
        FilePath = @"C:\Temp\report.docx",
        SourceAppId = "qq",
        SourceDisplayName = "QQ",
        Trigger = OpenTrigger.QqPreview
    };

    [Theory]
    [InlineData("report.docx", "report.docx")]
    [InlineData("report.docx - 腾讯文档", "report.docx")]
    [InlineData("report.docx - QQ", "report.docx")]
    [InlineData("  report.docx - QQNT  ", "report.docx")]
    public void Preview_titles_are_recognized(string title, string expected)
    {
        Assert.True(QqPreviewMatcher.IsPreviewTitle(title, out var fileName));
        Assert.Equal(expected, fileName);
    }

    [Theory]
    [InlineData("QQ")]
    [InlineData("腾讯文档")]
    [InlineData("report.unknown-ext")]
    [InlineData("bad|name.docx")]
    [InlineData("")]
    public void Non_preview_titles_are_ignored(string title)
    {
        Assert.False(QqPreviewMatcher.IsPreviewTitle(title, out _));
    }

    [Fact]
    public void Qq_preview_is_treated_as_automatic_open()
    {
        var config = ConfigDefaults.Create();
        config.Settings.AutoOpenOnArrival = false;

        var decision = _rules.Decide(config, QqRequest(), Docx());

        Assert.Equal(OpenAction.Skip, decision.Action);
        Assert.Equal("auto-open-off", decision.RuleId);
    }

    [Fact]
    public void Qq_preview_respects_disabled_source()
    {
        var config = ConfigDefaults.Create();
        config.Sources["qq"].Enabled = false;

        var decision = _rules.Decide(config, QqRequest(), Docx());

        Assert.Equal(OpenAction.Skip, decision.Action);
        Assert.Equal("source-disabled", decision.RuleId);
    }

    [Fact]
    public void Qq_preview_uses_extension_policy_when_enabled()
    {
        var config = ConfigDefaults.Create();
        var decision = _rules.Decide(config, QqRequest(), Docx());

        Assert.Equal(config.Extensions[".docx"].Action, decision.Action);
    }

    [Fact]
    public void Preview_interceptor_defaults_on()
    {
        Assert.True(ConfigDefaults.Create().Settings.InterceptQqPreview);
    }

    [Fact]
    public void Path_resolver_finds_direct_and_nested_files()
    {
        using var temp = new TempDir();
        var direct = temp.WriteText("a.docx", "x");
        var nestedDir = Path.Combine(temp.Path, "nested", "deeper");
        Directory.CreateDirectory(nestedDir);
        var nested = Path.Combine(nestedDir, "b.docx");
        File.WriteAllText(nested, "y");

        var roots = new[] { temp.Path };
        Assert.Equal(Path.GetFullPath(direct), PreviewPathResolver.Find("a.docx", roots));
        Assert.Equal(Path.GetFullPath(nested), PreviewPathResolver.Find("B.DOCX", roots));
        Assert.Null(PreviewPathResolver.Find("missing.docx", roots));
    }

    [Fact]
    public void Path_resolver_prefers_newest_when_duplicated()
    {
        using var temp = new TempDir();
        var subA = Path.Combine(temp.Path, "a");
        Directory.CreateDirectory(subA);
        var oldFile = Path.Combine(subA, "report.docx");
        File.WriteAllText(oldFile, "old");
        File.SetLastWriteTimeUtc(oldFile, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var sub = Path.Combine(temp.Path, "sub");
        Directory.CreateDirectory(sub);
        var newFile = Path.Combine(sub, "report.docx");
        File.WriteAllText(newFile, "new");
        File.SetLastWriteTimeUtc(newFile, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

        var found = PreviewPathResolver.Find("report.docx", new[] { temp.Path });

        Assert.Equal(Path.GetFullPath(newFile), found);
    }
}
