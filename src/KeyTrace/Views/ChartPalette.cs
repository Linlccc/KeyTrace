using AwAUI;

namespace KeyTrace.Views;

/// <summary>图表系列配色：强调蓝 + 中性石板灰，深浅底色下都保持清晰。</summary>
static class ChartPalette
{
    public static readonly Color Accent = Color.FromRgb(0x3b, 0x76, 0xe8);
    public static readonly Color Muted = Color.FromRgb(0x8f, 0x97, 0xa6);
    public static readonly Color AccentLight = Color.FromRgb(0x9d, 0xba, 0xf7);
    public static readonly Color MutedLight = Color.FromRgb(0xc4, 0xc9, 0xd2);
}
