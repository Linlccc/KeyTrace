using AwAUI;

namespace KeyTrace.Views;

/// <summary>图表系列配色：取像素调色板的四条色阶，深浅底色下都保持清晰。</summary>
static class ChartPalette
{
    public static readonly Color Coral = Color.FromRgb(0xe8, 0x6a, 0x5a);
    public static readonly Color Sea = Color.FromRgb(0x6f, 0xb7, 0xa5);
    public static readonly Color Gold = Color.FromRgb(0xf2, 0xc1, 0x4e);
    public static readonly Color Leaf = Color.FromRgb(0x94, 0xb8, 0x6a);
    public static readonly Color CoralLight = Color.FromRgb(0xff, 0xb0, 0x8a);
    public static readonly Color SeaLight = Color.FromRgb(0xbf, 0xe3, 0xd0);
    public static readonly Color GoldLight = Color.FromRgb(0xff, 0xe6, 0xa3);
    public static readonly Color LeafLight = Color.FromRgb(0xd4, 0xe3, 0x9a);
    public static readonly Color Ink = Color.FromRgb(0x1a, 0x1a, 0x2e);
    public static readonly Color Paper = Color.FromRgb(0xf4, 0xf1, 0xe8);

    public static Color For(Components.KtSeriesColor color) => color switch
    {
        Components.KtSeriesColor.Sea => Sea,
        Components.KtSeriesColor.Gold => Gold,
        Components.KtSeriesColor.Leaf => Leaf,
        Components.KtSeriesColor.CoralLight => CoralLight,
        Components.KtSeriesColor.SeaLight => SeaLight,
        Components.KtSeriesColor.GoldLight => GoldLight,
        Components.KtSeriesColor.LeafLight => LeafLight,
        Components.KtSeriesColor.Ink => Ink,
        _ => Coral,
    };
}
