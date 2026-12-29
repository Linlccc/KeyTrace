using System.Globalization;
using KeyTrace.Services;

namespace KeyTrace.Views;

public sealed record RankedKey(int Rank, KeyCount Item);

/// <summary>多个页面共用的样式与排名换算。</summary>
internal static class ViewText
{
    /// <summary>记录状态对应的样式后缀：ok / warn / danger / idle。</summary>
    public static string StatusVariant(RecordingStatus status) => status switch
    {
        RecordingStatus.Running => "ok",
        RecordingStatus.Paused => "warn",
        RecordingStatus.NoPermission or RecordingStatus.Error => "danger",
        _ => "idle",
    };

    public static string StatusDot(RecordingStatus status) => "kt-status-dot kt-dot-" + StatusVariant(status);

    /// <summary>热力分级 0–5，按相对最高值的比例划分。</summary>
    public static int HeatLevel(long count, long max)
    {
        if (max <= 0 || count <= 0) return 0;
        return ((double)count / max) switch
        {
            < 0.05 => 1,
            < 0.12 => 2,
            < 0.25 => 3,
            < 0.5 => 4,
            _ => 5,
        };
    }

    public static RankedKey[] TopKeys(StatsSnapshot snap, int count)
        => [.. snap.Keys.Take(count).Select((item, index) => new RankedKey(index + 1, item))];

    public static string RankBadge(int rank) => "kt-rank " + (rank <= 3 ? "kt-rank-" + Num(rank) : "kt-rank-n");

    public static string WidthStyle(long part, long total)
        => part <= 0 || total <= 0 ? "width:0%" : "width:" + ((double)part / total * 100).ToString("0.###", CultureInfo.InvariantCulture) + "%";

    /// <summary>移动距离换算为标准足球场长度（105 米）。</summary>
    public static string FootballFields(double distancePx)
        => Fmt.PxToMeters(distancePx) / 105 < 0.1 ? "≈ 不到 0.1 个足球场" : $"≈ {Fmt.FootballFields(distancePx)} 个足球场长度";

    public static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);
}
