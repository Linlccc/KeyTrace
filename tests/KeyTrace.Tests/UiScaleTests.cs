using AwAUI;
using AwAUI.Platform;
using KeyTrace.Models;
using KeyTrace.Services;
using Xunit;

namespace KeyTrace.Tests;

public sealed class UiScaleTests
{
    static readonly Rect s_laptop = new(0, 30, 1512, 920);

    [Fact]
    public void Available_LeavesOutStepsThatDoNotFitTheScreen()
    {
        Assert.Equal(UiScale.Steps, UiScale.Available(null));
        Assert.Equal([75, 90, 100, 110, 125], UiScale.Available(s_laptop));
        // 屏幕再小也保留 100% 及以下
        Assert.Equal([75, 90, 100], UiScale.Available(new Rect(0, 0, 1024, 700)));
    }

    [Theory]
    [InlineData(200, 125)]
    [InlineData(110, 110)]
    [InlineData(75, 75)]
    public void Effective_FallsBackToLargestFittingStep(int preferred, int expected)
        => Assert.Equal(expected, UiScale.Effective(preferred, s_laptop));

    [Theory]
    [InlineData(100, 1, 110)]
    [InlineData(125, 1, 125)]
    [InlineData(100, -1, 90)]
    [InlineData(75, -1, 75)]
    [InlineData(125, 0, 100)]
    public void Step_StaysWithinAvailableRange(int current, int direction, int expected)
        => Assert.Equal(expected, UiScale.Step(current, direction, s_laptop));

    [Fact]
    public void InitialSize_StaysWithinWorkArea()
    {
        Size size = UiScale.InitialSize(125, s_laptop);
        Assert.InRange(size.Width, UiScale.MinWidth * 1.25f, s_laptop.Width);
        Assert.InRange(size.Height, UiScale.MinHeight * 1.25f, s_laptop.Height);
    }

    [Theory]
    [InlineData(125, 125)]
    [InlineData(128, 125)]
    [InlineData(-5, 75)]
    [InlineData(int.MaxValue, 200)]
    public void Preference_IsPersistedAndNormalized(int stored, int expected)
    {
        MemoryPreferencesStore store = new();
        store.SetInt("uiScale", stored);
        AppPreferences prefs = new();
        prefs.Attach(store);
        Assert.Equal(expected, prefs.UiScale);
        prefs.SetUiScale(110);
        Assert.Equal(110, store.GetInt("uiScale", 0));
    }
}
