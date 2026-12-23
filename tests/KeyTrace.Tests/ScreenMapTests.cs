using AwAUI;
using AwAUI.Platform;
using KeyTrace.Views;
using Xunit;

namespace KeyTrace.Tests;

public sealed class ScreenMapTests
{
    static Screen Make(double x, double y, double w, double h, double scaling = 1, bool primary = false)
        => new(primary ? "Primary" : "Display", new Rect((float)x, (float)y, (float)w, (float)h), new Rect((float)x, (float)y, (float)w, (float)h), scaling, primary);

    [Fact]
    public void Build_WithoutUsableScreens_ReturnsNull()
    {
        Assert.Null(ScreenMap.Build(null, rawIsPhysical: true, hasPointer: false, 0, 0));
        Assert.Null(ScreenMap.Build([], rawIsPhysical: true, hasPointer: false, 0, 0));
        Assert.Null(ScreenMap.Build([Make(0, 0, 0, 0)], rawIsPhysical: true, hasPointer: false, 0, 0));
    }

    [Fact]
    public void Build_SingleScreen_FitsCanvasAndCentersPointer()
    {
        ScreenMap.Layout? layout = ScreenMap.Build([Make(0, 0, 1920, 1080, primary: true)], rawIsPhysical: true, hasPointer: true, 960, 540);

        Assert.NotNull(layout);
        Assert.True(layout.CanvasWidth <= ScreenMap.MaxCanvasWidth);
        Assert.True(layout.CanvasHeight <= ScreenMap.MaxCanvasHeight);
        Assert.Equal(16.0 / 9.0, layout.CanvasWidth / layout.CanvasHeight, 2);

        ScreenMap.Cell cell = Assert.Single(layout.Cells);
        Assert.Equal("显示器 1", cell.Label);
        Assert.Equal("1920 × 1080", cell.Resolution);
        Assert.True(cell.IsPrimary);
        Assert.Equal(0, cell.X);
        Assert.Equal(0, cell.Y);
        Assert.Equal(layout.CanvasWidth, cell.Width, 2);
        Assert.Equal(layout.CanvasHeight, cell.Height, 2);

        Assert.True(layout.HasPointer);
        Assert.True(layout.OnScreen);
        Assert.Equal(0, layout.ActiveIndex);
        Assert.Equal(cell, layout.Active);
        Assert.Equal(960, layout.GlobalX, 6);
        Assert.Equal(540, layout.GlobalY, 6);
        Assert.Equal(0.5, layout.RatioX, 6);
        Assert.Equal(0.5, layout.RatioY, 6);
        Assert.Equal("正中心", layout.Region);
        Assert.Equal(layout.CanvasWidth / 2, layout.PointerX, 2);
        Assert.Equal(layout.CanvasHeight / 2, layout.PointerY, 2);
        Assert.Equal("共 1 块显示器 · 主屏 1920 × 1080", layout.Summary);
    }

    [Fact]
    public void Build_PhysicalPointer_AppliesPerScreenScalingAndNegativeOrigin()
    {
        Screen[] screens =
        [
            Make(0, 0, 1536, 864, scaling: 1.25, primary: true),
            Make(1536, -144, 2048, 1152, scaling: 1.25),
        ];

        ScreenMap.Layout? layout = ScreenMap.Build(screens, rawIsPhysical: true, hasPointer: true, 3795, 845);

        Assert.NotNull(layout);
        Assert.Equal(520, layout.CanvasWidth, 2);
        Assert.Equal(167.14, layout.CanvasHeight, 2);

        Assert.Equal(2, layout.Cells.Count);
        ScreenMap.Cell primary = layout.Cells[0];
        ScreenMap.Cell external = layout.Cells[1];
        Assert.Equal("显示器 1", primary.Label);
        Assert.Equal("1920 × 1080", primary.Resolution);
        Assert.True(primary.IsPrimary);
        Assert.Equal(0, primary.X, 2);
        Assert.Equal(20.89, primary.Y, 2);
        Assert.Equal(222.86, primary.Width, 2);
        Assert.Equal(125.36, primary.Height, 2);

        Assert.Equal("显示器 2", external.Label);
        Assert.Equal("2560 × 1440", external.Resolution);
        Assert.False(external.IsPrimary);
        Assert.Equal(222.86, external.X, 2);
        Assert.Equal(0, external.Y, 2);
        Assert.Equal(297.14, external.Width, 2);
        Assert.Equal(167.14, external.Height, 2);

        Assert.Equal(1, layout.ActiveIndex);
        Assert.Equal(external, layout.Active);
        Assert.Equal(3036, layout.GlobalX, 6);
        Assert.Equal(676, layout.GlobalY, 6);
        Assert.Equal(1500, layout.LocalX, 6);
        Assert.Equal(820, layout.LocalY, 6);
        Assert.Equal(1500.0 / 2048, layout.RatioX, 6);
        Assert.Equal(820.0 / 1152, layout.RatioY, 6);
        Assert.Equal("右下方", layout.Region);
        Assert.InRange(layout.PointerX, external.X, external.X + external.Width);
        Assert.InRange(layout.PointerY, external.Y, external.Y + external.Height);
        Assert.Equal("共 2 块显示器 · 主屏 1920 × 1080", layout.Summary);
    }

    [Fact]
    public void Build_LeftMonitor_OrdersByPositionAndHandlesNegativeRawCoordinates()
    {
        Screen[] screens =
        [
            Make(0, 0, 1920, 1080, primary: true),
            Make(-2560, -200, 2560, 1440),
        ];

        ScreenMap.Layout? layout = ScreenMap.Build(screens, rawIsPhysical: true, hasPointer: true, -1000, 100);

        Assert.NotNull(layout);
        ScreenMap.Cell left = layout.Cells[0];
        ScreenMap.Cell primary = layout.Cells[1];
        Assert.Equal("显示器 1", left.Label);
        Assert.False(left.IsPrimary);
        Assert.Equal(0, left.X, 2);
        Assert.Equal("显示器 2", primary.Label);
        Assert.True(primary.IsPrimary);

        Assert.Equal(0, layout.ActiveIndex);
        Assert.Equal(-1000, layout.GlobalX, 6);
        Assert.Equal(1560, layout.LocalX, 6);
        Assert.Equal(300, layout.LocalY, 6);
        Assert.Equal(1560.0 / 2560, layout.RatioX, 6);
        Assert.Equal(300.0 / 1440, layout.RatioY, 6);
        Assert.Equal("正上方", layout.Region);
    }

    [Fact]
    public void Build_MacLogicalPoints_SkipsScalingConversion()
    {
        ScreenMap.Layout? layout = ScreenMap.Build([Make(0, 0, 1440, 900, scaling: 2, primary: true)], rawIsPhysical: false, hasPointer: true, 720, 450);

        Assert.NotNull(layout);
        Assert.Equal(720, layout.GlobalX, 6);
        Assert.Equal(450, layout.GlobalY, 6);
        Assert.Equal(0.5, layout.RatioX, 6);
        Assert.Equal(0.5, layout.RatioY, 6);
        Assert.Equal("正中心", layout.Region);
        Assert.Equal("2880 × 1800", layout.Cells[0].Resolution);
    }

    [Fact]
    public void Build_TouchingScreens_BoundaryPixelBelongsToRightScreen()
    {
        Screen[] screens =
        [
            Make(0, 0, 1920, 1080, primary: true),
            Make(1920, 0, 1920, 1080),
        ];

        Assert.Equal(0, ScreenMap.Build(screens, rawIsPhysical: true, hasPointer: true, 1919, 500)!.ActiveIndex);
        Assert.Equal(1, ScreenMap.Build(screens, rawIsPhysical: true, hasPointer: true, 1920, 500)!.ActiveIndex);
        Assert.Equal(1, ScreenMap.Build(screens, rawIsPhysical: true, hasPointer: true, 3839, 1079)!.ActiveIndex);

        ScreenMap.Layout? outside = ScreenMap.Build(screens, rawIsPhysical: true, hasPointer: true, 3840, 0);
        Assert.NotNull(outside);
        Assert.True(outside.HasPointer);
        Assert.False(outside.OnScreen);
        Assert.Equal(-1, outside.ActiveIndex);
        Assert.Null(outside.Active);
    }

    [Fact]
    public void Build_PointerInGapOrUnknown_ReportsOffScreen()
    {
        Screen[] screens =
        [
            Make(0, 0, 1920, 1080, primary: true),
            Make(1920, 1080, 1920, 1080),
        ];

        ScreenMap.Layout? gap = ScreenMap.Build(screens, rawIsPhysical: true, hasPointer: true, 3000, 100);
        Assert.NotNull(gap);
        Assert.True(gap.HasPointer);
        Assert.False(gap.OnScreen);
        Assert.Equal(2, gap.Cells.Count);

        ScreenMap.Layout? unknown = ScreenMap.Build(screens, rawIsPhysical: true, hasPointer: false, 0, 0);
        Assert.NotNull(unknown);
        Assert.False(unknown.HasPointer);
        Assert.False(unknown.OnScreen);
        Assert.Equal(2, unknown.Cells.Count);
    }

    [Fact]
    public void Build_CustomLimits_ScalesCanvasToRequestedBounds()
    {
        Screen[] screens =
        [
            Make(0, 0, 1920, 1080, primary: true),
            Make(1920, 0, 2560, 1080),
        ];

        ScreenMap.Layout wide = ScreenMap.Build(screens, rawIsPhysical: true, hasPointer: true, 3000, 500, maxWidth: 560, maxHeight: 150)!;
        Assert.Equal(560, wide.CanvasWidth, 2);
        Assert.Equal(135, wide.CanvasHeight, 2);
        Assert.Equal(1, wide.ActiveIndex);
        Assert.Equal(2, wide.Cells.Count);
        Assert.Equal(560, wide.Cells[1].X + wide.Cells[1].Width, 2);

        Screen[] stacked =
        [
            Make(0, 0, 1920, 1080, primary: true),
            Make(0, 1080, 1920, 1080),
        ];
        ScreenMap.Layout tall = ScreenMap.Build(stacked, rawIsPhysical: true, hasPointer: true, 100, 100, maxWidth: 560, maxHeight: 150)!;
        Assert.Equal(133.33, tall.CanvasWidth, 2);
        Assert.Equal(150, tall.CanvasHeight, 2);
    }
}
