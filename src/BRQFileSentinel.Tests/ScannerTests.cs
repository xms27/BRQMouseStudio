using System.Security.Cryptography;
using System.Text;
using BRQFileSentinel.Core;
using BRQFileSentinel.Infrastructure;
using Xunit;

namespace BRQFileSentinel.Tests;

public sealed class ScannerTests
{
    [Fact]
    public async Task ScannerHashesWithoutExecutingAndReportsNoIndicatorCaveat()
    {
        string root = Path.Combine(Path.GetTempPath(), "brq-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        try
        {
            string file = Path.Combine(root, "plain.txt"); await File.WriteAllTextAsync(file, "harmless test bytes");
            var result = await new StaticScanner().ScanAsync(file);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("harmless test bytes"))).ToLowerInvariant(), result.Sha256);
            Assert.Contains(result.Findings, f => f.RuleId == "no-indicator");
            Assert.Contains("not establish", result.Findings[0].Detail, StringComparison.OrdinalIgnoreCase);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task ScannerFlagsDoubleExtensionAsReviewNotVerdict()
    {
        string root = Path.Combine(Path.GetTempPath(), "brq-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        try
        {
            string file = Path.Combine(root, "invoice.pdf.exe"); await File.WriteAllBytesAsync(file, [0x4D, 0x5A, 0, 0]);
            var result = await new StaticScanner().ScanAsync(file);
            Assert.Contains(result.Findings, f => f.RuleId == "double-extension" && f.Severity == FindingSeverity.Review);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task ScannerSkipsOversizeFiles()
    {
        string root = Path.Combine(Path.GetTempPath(), "brq-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        try
        {
            string file = Path.Combine(root, "large.bin"); await File.WriteAllBytesAsync(file, new byte[2 * 1024 * 1024]);
            var result = await new StaticScanner(1).ScanAsync(file);
            Assert.StartsWith("Skipped", result.Status);
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("free-trial", true, false, false)]
    [InlineData("starter", true, false, false)]
    [InlineData("pro", true, true, true)]
    [InlineData("ultimate", true, true, true)]
    public void LicenseEntitlementsMatchPublishedEditions(string edition, bool realtime, bool schedule, bool multiFolder)
    {
        var state = new LicenseState(true, edition, DateTimeOffset.UtcNow.AddDays(30), null);
        Assert.Equal(realtime, state.AllowsRealtime); Assert.Equal(schedule, state.AllowsSchedules); Assert.Equal(multiFolder, state.AllowsMultiFolder);
    }

    [Fact]
    public void PathExclusionsUseDirectoryBoundary()
    {
        string root = Path.Combine(Path.GetTempPath(), "brq-test");
        Assert.True(PathPolicy.IsExcluded(Path.Combine(root, "private", "x.txt"), [Path.Combine(root, "private")]));
        Assert.False(PathPolicy.IsExcluded(Path.Combine(root, "private-other", "x.txt"), [Path.Combine(root, "private")]));
    }
}
