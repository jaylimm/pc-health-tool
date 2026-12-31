using PcHealthTool.Services;

namespace PcHealthTool.Tests;

public class ProblemSearchTests
{
    [Theory]
    [InlineData("no sound", "no-sound")]
    [InlineData("sond", "no-sound")]
    [InlineData("my wi-fi is slow", "slow-internet")]
    [InlineData("why is my computer so slow", "pc-slow")]
    [InlineData("pc takes forever to turn on", "pc-takes-long-to-start")]
    [InlineData("blutooth", "bluetooth")]
    [InlineData("delete a program", "uninstall-app")]
    [InlineData("laptop crashed", "crashes")]
    [InlineData("edit registry", "registry-editor")]
    [InlineData("how do i screenshot", "screenshot")]
    [InlineData("printer not printing", "printer")]
    [InlineData("device manager", "device-manager")]
    [InlineData("internet keeps dropping", "slow-internet")]
    [InlineData("ethernet keeps dropping", "ethernet-drops")]
    [InlineData("change wallpaper", "wallpaper")]
    [InlineData("没有声音", "no-sound")]
    [InlineData("电脑很慢", "pc-slow")]
    [InlineData("网络很慢", "slow-internet")]
    [InlineData("wifi慢", "slow-internet")]
    [InlineData("蓝牙连不上", "bluetooth")]
    [InlineData("开机慢", "pc-takes-long-to-start")]
    [InlineData("卸载软件", "uninstall-app")]
    [InlineData("打印机", "printer")]
    [InlineData("注册表", "registry-editor")]
    [InlineData("声", "no-sound")]
    [InlineData("桌面壁纸", "wallpaper")]
    [InlineData("clear cache", "browser-cache")]
    [InlineData("delete cookies", "browser-cache")]
    [InlineData("清除缓存", "browser-cache")]
    [InlineData("temp files", "temp-files")]
    [InlineData("清理垃圾", "temp-files")]
    [InlineData("free up disk space", "storage-full")]
    [InlineData("C盘满了", "storage-full")]
    [InlineData("lock my computer", "lock-pc")]
    [InlineData("split screen", "snap-windows")]
    [InlineData("type emoji", "emoji")]
    [InlineData("black screen", "black-screen")]
    [InlineData("screen frozen", "black-screen")]
    [InlineData("关闭程序", "close-window")]
    [InlineData("reopen closed tab", "reopen-tab")]
    [InlineData("锁屏", "lock-pc")]
    [InlineData("分屏", "snap-windows")]
    [InlineData("录屏", "record-screen")]
    [InlineData("黑屏", "black-screen")]
    public void Find_PutsTheRightPlaceFirst(string query, string expectedId) =>
        Assert.Equal(expectedId, ProblemSearch.Find(query).FirstOrDefault()?.Id);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("?!")]
    [InlineData("xyzzy qwrtp")]
    [InlineData("葡萄")]
    public void Find_ReturnsNothingWhenNothingFits(string query) => Assert.Empty(ProblemSearch.Find(query));

    [Theory]
    [InlineData("regedit")]
    [InlineData("diskmgmt.msc")]
    public void RiskyTools_WarnFirst(string command)
    {
        var tool = Assert.Single(ProblemCatalog.All.Select(p => p.Target).OfType<ProblemTarget.Windows>(), w => w.Command == command);
        Assert.False(string.IsNullOrWhiteSpace(tool.Warning));
    }

    [Fact]
    public void EveryProblem_IsUnderExactlyOneTile_AndNoTileIsEmpty()
    {
        var perTile = ProblemCatalog.Topics.Select(t => ProblemCatalog.In(t.Topic)).ToList();
        Assert.All(perTile, Assert.NotEmpty);
        Assert.Equal(ProblemCatalog.All.Select(p => p.Id).Order(), perTile.SelectMany(p => p).Select(p => p.Id).Order());
    }

    [Fact]
    public void ProblemIds_AreUnique() => Assert.Distinct(ProblemCatalog.All.Select(p => p.Id));
}
