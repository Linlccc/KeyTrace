using KeyTrace.Models;
using KeyTrace.Services;
using Microsoft.Data.Sqlite;
using SharpHook.Data;
using Xunit;

namespace KeyTrace.Tests;

public sealed class WheelBurstTests
{
    static readonly long s_start = TimeUtil.ToUnixMs(DateTime.Today.AddHours(10));

    static MouseEventRecord Wheel(int ms, int steps, RecordType type = RecordType.Wheel, int x = 0)
        => new(s_start + ms, type, MouseButton.NoButton, x, 0, steps);

    [Fact]
    public void Add_MergesContinuousScrollingInSameDirection()
    {
        WheelBurst burst = new();
        // 总时长可以超过间隔，只要相邻两次足够接近
        for (int i = 0; i < 10; i++) Assert.Null(burst.Add(Wheel(i * 800, 2, x: i)));
        Assert.Equal(Wheel(0, 20, x: 9), burst.Take());
        Assert.Null(burst.Take());
    }

    [Theory]
    [InlineData(100, -1, RecordType.Wheel)]
    [InlineData(100, 1, RecordType.HorizontalWheel)]
    [InlineData(WheelBurst.GapMs + 1, 1, RecordType.Wheel)]
    public void Add_StartsNewRecordWhenScrollingChanges(int ms, int steps, RecordType type)
    {
        WheelBurst burst = new();
        burst.Add(Wheel(0, 3));
        Assert.Equal(Wheel(0, 3), burst.Add(Wheel(ms, steps, type)));
        Assert.Equal(Wheel(ms, steps, type), burst.Take());
    }

    [Fact]
    public void Add_SplitsAtMinuteBoundary()
    {
        WheelBurst burst = new();
        burst.Add(Wheel(59_900, 1));
        Assert.Equal(Wheel(59_900, 1), burst.Add(Wheel(60_000, 1)));
    }

    [Fact]
    public void TakeIfIdle_KeepsActiveScroll()
    {
        WheelBurst burst = new();
        burst.Add(Wheel(0, 1));
        Assert.Null(burst.TakeIfIdle(s_start + WheelBurst.GapMs));
        Assert.Equal(Wheel(0, 1), burst.TakeIfIdle(s_start + WheelBurst.GapMs + 1));
    }

    [Fact]
    public async Task RecordService_StoresOneRowAndKeepsTotalSteps()
    {
        string dir = Path.Combine(Path.GetTempPath(), "KeyTraceTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            StorageService storage = new(Path.Combine(dir, "stats.db"));
            LiveInputState live = new();
            using RecordService record = new(storage, live, new AppPreferences());
            for (int i = 0; i < 30; i++) record.RecordWheelSteps(true, 1, 5, 6, s_start + i * 20);
            await record.SynchronizeAsync();

            StatsSnapshot snap = await storage.QueryAsync(RangeSelection.Create(RangeKind.Today, DateTime.Now));
            Assert.Equal((30, 1), (snap.WheelUp, snap.WheelEvents));
            Assert.Equal(30, live.Snapshot().WheelSteps);
            EventPage page = await storage.QueryEventsAsync(new EventQuery { StartLocal = DateTime.Today, EndLocalExclusive = DateTime.Today.AddDays(1) });
            Assert.Equal("向上滚动 30 格", Assert.Single(page.Items).Action);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dir, recursive: true);
        }
    }
}
