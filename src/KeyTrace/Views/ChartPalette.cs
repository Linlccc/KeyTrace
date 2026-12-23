using AwAUI;

namespace KeyTrace.Views;

/// <summary>图表系列配色：信号蓝 + 暖石中性色，深浅底色下都保持清晰。</summary>
static class ChartPalette
{
    public static readonly Color Accent = Color.FromRgb(0x3b, 0x76, 0xe8);
    public static readonly Color Muted = Color.FromRgb(0x95, 0x8d, 0x7e);
    public static readonly Color AccentLight = Color.FromRgb(0x9d, 0xba, 0xf7);
    public static readonly Color MutedLight = Color.FromRgb(0xd0, 0xc9, 0xbb);
}
