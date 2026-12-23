using System.Collections.Generic;
using AwAUI;
using AwAUI.UI;

namespace KeyTrace.Views.Components;

/// <summary>像素风语义色调，供方形标签 / 提示条 / 徽章复用。</summary>
public enum KtTone
{
    Neutral,
    Accent,
    Info,
    Success,
    Warning,
    Danger,
}

/// <summary>图表系列取色，全部落在像素调色板的四条色阶上。</summary>
public enum KtSeriesColor
{
    Coral,
    Sea,
    Gold,
    Leaf,
    CoralLight,
    SeaLight,
    GoldLight,
    LeafLight,
    Ink,
}

public sealed record KtChipOption(string Value, string Label);

public sealed record KtBarSeries(string Name, IReadOnlyList<double> Values, KtSeriesColor Color = KtSeriesColor.Coral);

public sealed record KtLineSeries(string Name, IReadOnlyList<double> Values, KtSeriesColor Color = KtSeriesColor.Sea);

public sealed record KtDonutDatum(string Label, double Value, KtSeriesColor Color);

public static class KtProps
{
    public static bool SameSequence<T>(IReadOnlyList<T>? a, IReadOnlyList<T>? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
            if (!EqualityComparer<T>.Default.Equals(a[i], b[i])) return false;
        return true;
    }

    public static bool SameNumbers(IReadOnlyList<double>? a, IReadOnlyList<double>? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
            if (a[i] != b[i]) return false;
        return true;
    }

    public static bool SameBarSeries(IReadOnlyList<KtBarSeries>? a, IReadOnlyList<KtBarSeries>? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i].Name != b[i].Name || a[i].Color != b[i].Color || !SameNumbers(a[i].Values, b[i].Values))
                return false;
        }
        return true;
    }

    public static bool SameLineSeries(IReadOnlyList<KtLineSeries>? a, IReadOnlyList<KtLineSeries>? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i].Name != b[i].Name || a[i].Color != b[i].Color || !SameNumbers(a[i].Values, b[i].Values))
                return false;
        }
        return true;
    }
}

public static class KtStyles
{
    public static string Tag(KtTone tone) => tone switch
    {
        KtTone.Accent => "kt-tag kt-tag-accent",
        KtTone.Success => "kt-tag kt-tag-success",
        KtTone.Warning => "kt-tag kt-tag-warning",
        KtTone.Danger => "kt-tag kt-tag-danger",
        KtTone.Info => "kt-tag kt-tag-info",
        _ => "kt-tag kt-tag-neutral",
    };

    public static string Fill(KtSeriesColor color) => color switch
    {
        KtSeriesColor.Sea => "kt-fill-sea",
        KtSeriesColor.Gold => "kt-fill-gold",
        KtSeriesColor.Leaf => "kt-fill-leaf",
        KtSeriesColor.CoralLight => "kt-fill-coral-light",
        KtSeriesColor.SeaLight => "kt-fill-sea-light",
        KtSeriesColor.GoldLight => "kt-fill-gold-light",
        KtSeriesColor.LeafLight => "kt-fill-leaf-light",
        KtSeriesColor.Ink => "kt-fill-ink",
        _ => "kt-fill-coral",
    };

    public static string Swatch(KtSeriesColor color) => "kt-swatch " + Fill(color);
}
