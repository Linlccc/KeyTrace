using KeyTrace.Services;

namespace KeyTrace.Models;

/// <summary>某一天的输入合计。</summary>
public sealed record DayTotals(DateOnly Date, TodayCounters Totals);

/// <summary>今天之前的全部历史：每个活跃日的合计，以及用过的按键。</summary>
public sealed record CareerHistory(IReadOnlyList<DayTotals> Days, IReadOnlyList<KeyCode> UsedKeys)
{
    public static CareerHistory Empty { get; } = new([], []);
}

public enum GameMetric
{
    Keys,
    Clicks,
    Wheel,
    Meters,
    ActiveDays,
    Streak,
    BestDayKeys,
    UsedKeys,
}

/// <summary>每日任务：当天某项输入达到目标即完成，奖励经验。</summary>
public sealed record Quest(GameMetric Metric, string Name, long Target, long Reward)
{
    public string Goal => Metric switch
    {
        GameMetric.Clicks => $"点击鼠标 {Fmt.Num(Target)} 次",
        GameMetric.Wheel => $"滚动滚轮 {Fmt.Num(Target)} 格",
        GameMetric.Meters => $"移动指针 {Fmt.Num(Target)} 米",
        _ => $"按下按键 {Fmt.Num(Target)} 次",
    };
}

public sealed record QuestState(Quest Quest, long Value)
{
    public bool Done => Value >= Quest.Target;
}

/// <summary>成就：Tier 1–3 对应铜、银、金。</summary>
public sealed record Achievement(string Id, GameMetric Metric, int Tier, string Name, string Desc, long Target);

public sealed record AchievementState(Achievement Item, long Value)
{
    public bool Done => Value >= Item.Target;
}

/// <summary>角色属性，取值 0–99。</summary>
public sealed record HeroAttribute(string Name, string Source, int Value);

/// <summary>今日讨伐进度：当天获得的经验就是对怪物造成的伤害。</summary>
public sealed record BattleState(int Index, long MaxHp, long Hp)
{
    /// <summary>每第 5 只是首领。</summary>
    public bool IsBoss => Index % 5 == 4;
}

/// <summary>角色当前状态的不可变快照。</summary>
public sealed record PlayerState(
    DateOnly Date,
    TodayCounters Today,
    int Level,
    long TotalXp,
    long LevelXp,
    long LevelNeed,
    long TodayXp,
    int Streak,
    int ActiveDays,
    IReadOnlyList<QuestState> Quests,
    IReadOnlyList<AchievementState> Achievements,
    IReadOnlyList<HeroAttribute> Attributes)
{
    public string Title => GameRules.TitleOf(Level);

    public int QuestsDone => Quests.Count(q => q.Done);

    public int AchievementsDone => Achievements.Count(a => a.Done);
}

/// <summary>等级、任务、成就与讨伐的全部数值规则；只依赖输入统计，不额外保存进度。</summary>
public static class GameRules
{
    /// <summary>称号及其解锁等级。</summary>
    public static readonly IReadOnlyList<(int Level, string Name)> Titles =
    [
        (1, "新手村民"), (5, "键盘学徒"), (10, "指尖游侠"), (20, "节奏剑士"), (30, "机械骑士"),
        (45, "风暴法师"), (60, "键域领主"), (80, "传说勇者"), (100, "键盘之神"),
    ];

    static readonly Quest[] s_keyQuests =
        [new(GameMetric.Keys, "铁指试炼", 1500, 150), new(GameMetric.Keys, "铁指试炼", 3000, 300), new(GameMetric.Keys, "铁指试炼", 5000, 500)];

    static readonly Quest[] s_clickQuests =
        [new(GameMetric.Clicks, "百步穿杨", 400, 150), new(GameMetric.Clicks, "百步穿杨", 800, 300), new(GameMetric.Clicks, "百步穿杨", 1500, 500)];

    static readonly Quest[] s_roamQuests =
    [
        new(GameMetric.Wheel, "转动齿轮", 80, 150), new(GameMetric.Wheel, "转动齿轮", 200, 300),
        new(GameMetric.Meters, "长途跋涉", 100, 150), new(GameMetric.Meters, "长途跋涉", 300, 300),
    ];

    public static readonly IReadOnlyList<Achievement> Achievements =
    [
        new("keys-1", GameMetric.Keys, 1, "初试锋芒", "累计按键 1 万次", 10_000),
        new("keys-2", GameMetric.Keys, 2, "键若游龙", "累计按键 10 万次", 100_000),
        new("keys-3", GameMetric.Keys, 3, "百万雄师", "累计按键 100 万次", 1_000_000),
        new("clicks-1", GameMetric.Clicks, 1, "点石成金", "累计点击 5 千次", 5_000),
        new("clicks-2", GameMetric.Clicks, 2, "连珠神射", "累计点击 5 万次", 50_000),
        new("clicks-3", GameMetric.Clicks, 3, "百发百中", "累计点击 50 万次", 500_000),
        new("wheel-1", GameMetric.Wheel, 1, "滚滚向前", "累计滚动 1 千格", 1_000),
        new("wheel-2", GameMetric.Wheel, 2, "车轮不息", "累计滚动 1 万格", 10_000),
        new("wheel-3", GameMetric.Wheel, 3, "永动齿轮", "累计滚动 10 万格", 100_000),
        new("move-1", GameMetric.Meters, 1, "晨跑一圈", "指针累计移动 1 公里", 1_000),
        new("move-2", GameMetric.Meters, 2, "郊野远征", "指针累计移动 10 公里", 10_000),
        new("move-3", GameMetric.Meters, 3, "全程马拉松", "指针累计移动 42.195 公里", 42_195),
        new("days-1", GameMetric.ActiveDays, 1, "一周旅人", "累计活跃 7 天", 7),
        new("days-2", GameMetric.ActiveDays, 2, "满月之约", "累计活跃 30 天", 30),
        new("days-3", GameMetric.ActiveDays, 3, "半载老兵", "累计活跃 180 天", 180),
        new("streak-1", GameMetric.Streak, 1, "三日不辍", "连续活跃 3 天", 3),
        new("streak-2", GameMetric.Streak, 2, "七星连珠", "连续活跃 7 天", 7),
        new("streak-3", GameMetric.Streak, 3, "月度全勤", "连续活跃 30 天", 30),
        new("best-1", GameMetric.BestDayKeys, 1, "火力初开", "单日按键 5 千次", 5_000),
        new("best-2", GameMetric.BestDayKeys, 2, "万键狂潮", "单日按键 1 万次", 10_000),
        new("best-3", GameMetric.BestDayKeys, 3, "键盘冒烟", "单日按键 2 万次", 20_000),
        new("used-1", GameMetric.UsedKeys, 1, "键位探索", "用过 30 个不同按键", 30),
        new("used-2", GameMetric.UsedKeys, 2, "键位行家", "用过 60 个不同按键", 60),
        new("used-3", GameMetric.UsedKeys, 3, "全键制霸", "用过 90 个不同按键", 90),
    ];

    /// <summary>输入换算的经验：按键 1、点击 2、滚轮每格 1、移动每米 1。</summary>
    public static long XpOf(TodayCounters totals) => totals.Keys + totals.Clicks * 2 + totals.WheelSteps + Meters(totals);

    static long Meters(TodayCounters totals) => (long)Fmt.PxToMeters(totals.DistancePx);

    static long Measure(GameMetric metric, TodayCounters totals) => metric switch
    {
        GameMetric.Clicks => totals.Clicks,
        GameMetric.Wheel => totals.WheelSteps,
        GameMetric.Meters => Meters(totals),
        _ => totals.Keys,
    };

    /// <summary>某一天的三个任务，由日期唯一确定，因此历史奖励可以随时重算。</summary>
    public static IReadOnlyList<Quest> QuestsOf(DateOnly date)
    {
        uint hash = unchecked((uint)date.DayNumber * 2654435761u);
        return
        [
            s_keyQuests[(hash >> 8) % (uint)s_keyQuests.Length],
            s_clickQuests[(hash >> 14) % (uint)s_clickQuests.Length],
            s_roamQuests[(hash >> 20) % (uint)s_roamQuests.Length],
        ];
    }

    static IReadOnlyList<QuestState> Evaluate(DateOnly date, TodayCounters totals)
        => [.. QuestsOf(date).Select(quest => new QuestState(quest, Measure(quest.Metric, totals)))];

    /// <summary>升到指定等级所需的累计经验；每级比上一级多 500。</summary>
    public static long XpForLevel(int level)
    {
        long steps = level - 1;
        return 1500 * steps + 250 * steps * (steps - 1);
    }

    public static int LevelOf(long xp)
    {
        int level = 1;
        while (XpForLevel(level + 1) <= xp) level++;
        return level;
    }

    public static string TitleOf(int level) => Titles.Last(title => title.Level <= level).Name;

    /// <summary>按当天伤害推算正在对战的怪物；怪物生命逐只增加，首领为 2.5 倍。</summary>
    public static BattleState BattleOf(long damage)
    {
        long left = Math.Max(0, damage);
        for (int index = 0; ; index++)
        {
            long hp = 200 + 50L * index;
            if (index % 5 == 4) hp = hp * 5 / 2;
            if (left < hp) return new BattleState(index, hp, hp - left);
            left -= hp;
        }
    }

    public static PlayerState Build(CareerHistory history, int usedKeys, DateOnly today, TodayCounters counters)
    {
        bool activeToday = XpOf(counters) > 0;
        TodayCounters sum = counters;
        long historyXp = 0;
        long bestDay = counters.Keys;
        int run = 0;
        int longest = 0;
        DateOnly previous = DateOnly.MinValue;
        foreach (DayTotals day in history.Days)
        {
            TodayCounters t = day.Totals;
            sum = new TodayCounters(sum.Keys + t.Keys, sum.Clicks + t.Clicks, sum.WheelSteps + t.WheelSteps, sum.DistancePx + t.DistancePx);
            historyXp += XpOf(t) + Evaluate(day.Date, t).Where(q => q.Done).Sum(q => q.Quest.Reward);
            bestDay = Math.Max(bestDay, t.Keys);
            run = previous.AddDays(1) == day.Date ? run + 1 : 1;
            longest = Math.Max(longest, run);
            previous = day.Date;
        }
        // 今天还没有输入时，从昨天开始计算，不会让连续天数在清晨归零
        int streak = history.Days.Count > 0 && previous == today.AddDays(-1) ? run : 0;
        if (activeToday) streak++;
        longest = Math.Max(longest, streak);
        int activeDays = history.Days.Count + (activeToday ? 1 : 0);

        IReadOnlyList<QuestState> quests = Evaluate(today, counters);
        long todayXp = XpOf(counters);
        long xp = historyXp + todayXp + quests.Where(q => q.Done).Sum(q => q.Quest.Reward);
        int level = LevelOf(xp);
        long floor = XpForLevel(level);

        long ValueOf(GameMetric metric) => metric switch
        {
            GameMetric.ActiveDays => activeDays,
            GameMetric.Streak => longest,
            GameMetric.BestDayKeys => bestDay,
            GameMetric.UsedKeys => usedKeys,
            _ => Measure(metric, sum),
        };

        int Scale(double dailyAverage, double full) => (int)Math.Clamp(Math.Round(dailyAverage / full * 99), 0, 99);
        double days = Math.Max(1, activeDays);
        return new PlayerState(today, counters, level, xp, xp - floor, XpForLevel(level + 1) - floor, todayXp, streak, activeDays,
            quests,
            [.. Achievements.Select(item => new AchievementState(item, ValueOf(item.Metric)))],
            [
                new HeroAttribute("力量", "日均按键", Scale(sum.Keys / days, 10_000)),
                new HeroAttribute("精准", "日均点击", Scale(sum.Clicks / days, 5_000)),
                new HeroAttribute("感知", "日均滚轮", Scale(sum.WheelSteps / days, 1_500)),
                new HeroAttribute("敏捷", "日均移动", Scale(Meters(sum) / days, 2_000)),
                new HeroAttribute("耐力", "活跃天数", Scale(activeDays, 100)),
            ]);
    }
}
