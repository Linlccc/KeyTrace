using KeyTrace.Models;
using KeyTrace.Native;
using KeyTrace.Services;
using SharpHook.Data;
using Xunit;

namespace KeyTrace.Tests;

public sealed class GameRulesTests
{
    static readonly DateOnly s_today = new(2026, 5, 20);

    static DayTotals Day(int daysAgo, long keys) => new(s_today.AddDays(-daysAgo), new TodayCounters(keys, 0, 0, 0));

    static PlayerState Build(long keysToday, params DayTotals[] days)
        => GameRules.Build(new CareerHistory(days, []), 0, s_today, new TodayCounters(keysToday, 0, 0, 0));

    [Fact]
    public void LevelOf_MatchesThresholds()
    {
        Assert.Equal(1, GameRules.LevelOf(0));
        for (int level = 2; level <= 120; level++)
        {
            Assert.Equal(level, GameRules.LevelOf(GameRules.XpForLevel(level)));
            Assert.Equal(level - 1, GameRules.LevelOf(GameRules.XpForLevel(level) - 1));
        }
    }

    [Theory]
    [InlineData(0, 0, 200)]
    [InlineData(199, 0, 1)]
    [InlineData(200, 1, 250)]
    public void BattleOf_AdvancesWhenMonsterIsDefeated(long damage, int index, long hp)
    {
        BattleState battle = GameRules.BattleOf(damage);
        Assert.Equal(index, battle.Index);
        Assert.Equal(hp, battle.Hp);
    }

    [Fact]
    public void BattleOf_EveryFifthMonsterIsBoss()
    {
        BattleState boss = GameRules.BattleOf(200 + 250 + 300 + 350);
        Assert.True(boss.IsBoss);
        Assert.Equal(1000, boss.MaxHp);
        Assert.False(GameRules.BattleOf(200 + 250 + 300 + 350 + 1000).IsBoss);
    }

    [Fact]
    public void QuestsOf_IsStableAndCoversThreeKinds()
    {
        for (int i = 0; i < 400; i++)
        {
            IReadOnlyList<Quest> quests = GameRules.QuestsOf(s_today.AddDays(i));
            Assert.Equal(quests, GameRules.QuestsOf(s_today.AddDays(i)));
            Assert.Equal(3, quests.Select(q => q.Metric).Distinct().Count());
        }
    }

    [Fact]
    public void Build_CountsStreakFromYesterdayBeforeFirstInput()
    {
        DayTotals[] days = [Day(9, 10), Day(3, 10), Day(2, 10), Day(1, 10)];
        Assert.Equal(3, Build(0, days).Streak);
        Assert.Equal(4, Build(1, days).Streak);
        Assert.Equal(5, Build(1, days).ActiveDays);
        Assert.Equal(1, Build(1, Day(2, 10)).Streak);
        Assert.Equal(0, Build(0, Day(2, 10)).Streak);
    }

    [Fact]
    public void Build_AddsQuestRewardsAndAchievements()
    {
        PlayerState state = Build(10_000);
        long reward = state.Quests.Where(q => q.Done).Sum(q => q.Quest.Reward);
        Assert.True(reward > 0);
        Assert.Equal(10_000 + reward, state.TotalXp);
        Assert.True(state.Achievements.Single(a => a.Item.Id == "keys-1").Done);
        Assert.True(state.Achievements.Single(a => a.Item.Id == "best-2").Done);
        Assert.False(state.Achievements.Single(a => a.Item.Id == "keys-2").Done);
    }

    [Fact]
    public void Sprites_RenderForEveryTitleAndMonster()
    {
        Assert.All(GameRules.Titles, title => Assert.NotNull(PixelSprites.Hero(title.Level)));
        for (int i = 0; i < 12; i++) Assert.NotEmpty(PixelSprites.Monster(new BattleState(i, 100, 100)).Name);
    }

    [Fact]
    public void Progress_AnnouncesOnlyNewResults()
    {
        LiveInputState live = new();
        live.SetStatus(RecordingStatus.Running);
        GameProgress progress = new();
        List<GameNotice> notices = [];
        using ManualResetEventSlim loaded = new();
        progress.Noticed += notices.Add;
        progress.Attach(new NullStatsSource(), live, action => { action(); loaded.Set(); });
        progress.Refresh();
        Assert.True(loaded.Wait(TimeSpan.FromSeconds(5)));
        Assert.Equal(1, progress.State!.Level);
        Assert.Empty(notices);

        live.SeedToday(10_000, 0, 0, 0);
        progress.Refresh();
        Assert.Contains(notices, n => n.Kind == GameNoticeKind.LevelUp);
        Assert.Contains(notices, n => n.Kind == GameNoticeKind.Quest);
        Assert.Contains(notices, n => n.Kind == GameNoticeKind.Achievement);
        int count = notices.Count;
        progress.Refresh();
        Assert.Equal(count, notices.Count);
    }

}
