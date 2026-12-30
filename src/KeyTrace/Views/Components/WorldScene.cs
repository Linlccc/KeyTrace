using System.Globalization;
using AwAUI.UI;

namespace KeyTrace.Views.Components;

/// <summary>页面背后的像素世界：天空、远山与草地分层排列，切换页面时以不同速度横向移动。</summary>
public sealed class WorldScene : Component
{
    const int ColumnWidth = 24;
    /// <summary>宽屏上缩小界面时可视宽度会超过 3400px，再加上镜头位移仍需铺满。</summary>
    const int Columns = 168;

    static readonly (int X, int Y, int Size)[] s_clouds = [(90, 60, 1), (430, 150, 0), (760, 40, 1), (1180, 120, 0), (1500, 56, 1), (1900, 140, 0), (2300, 70, 1), (2720, 130, 0), (3100, 50, 1), (3560, 110, 0)];

    /// <summary>当前页面序号，决定镜头位置。</summary>
    public int Position { get; set; }

    protected override Node Build() => new Div
    {
        Class = "kt-world",
        Children =
        [
            new Div { Class = "kt-world-orb" },
            new Div
            {
                Class = "kt-world-layer",
                Style = Shift(24),
                Children = [.. s_clouds.Select(c => new Div { Class = c.Size == 0 ? "kt-cloud kt-cloud-sm" : "kt-cloud", Style = $"left:{Px(c.X)};top:{Px(c.Y)}" })],
            },
            new Div { Class = "kt-world-layer kt-world-far", Style = Shift(48), Children = Hills(168, 72, 0.11, 0.031) },
            new Div { Class = "kt-world-layer kt-world-near", Style = Shift(96), Children = Hills(64, 32, 0.23, 0.07) },
        ],
    };

    static NodeList Hills(double baseHeight, double range, double a, double b)
    {
        NodeList hills = [];
        for (int i = 0; i < Columns; i++)
        {
            double wave = (Math.Sin(i * a) + Math.Sin(i * b + 1.7)) / 2;
            int height = (int)Math.Round((baseHeight + range * wave) / 8) * 8;
            hills.Add(new Div { Class = "kt-hill", Style = $"width:{Px(ColumnWidth + 1)};height:{Px(height)}" });
        }
        return hills;
    }

    string Shift(int step) => $"transform:translateX({Px(-step * Position)})";

    static string Px(int value) => value.ToString(CultureInfo.InvariantCulture) + "px";

    protected override bool PropsEqual(Component other) => other is WorldScene o && Position == o.Position;

    protected override void AdoptProps(Component other) => Position = ((WorldScene)other).Position;
}
