using System.Collections.Generic;
using KeyTrace.Services;
using SharpHook.Data;
using Xunit;

namespace KeyTrace.Tests;

public sealed class LiveInputStateTests
{
    [Fact]
    public void StatusChanges_RaiseEventAndExposeLabels()
    {
        LiveInputState state = new();
        int changes = 0;
        state.StatusChanged += () => changes++;

        Assert.Equal(RecordingStatus.Starting, state.Status);
        state.SetStatus(RecordingStatus.Running);
        Assert.Equal(1, changes);
        Assert.Equal("记录中", state.StatusTitle);
        Assert.Equal("正在后台记录键鼠活动", state.StatusDetail);

        state.SetStatus(RecordingStatus.Running);
        Assert.Equal(1, changes);

        state.SetStatus(RecordingStatus.Error, "钩子启动失败");
        Assert.Equal("记录异常", state.StatusTitle);
        Assert.Equal("钩子启动失败", state.StatusDetail);
    }

    [Fact]
    public void SetPaused_SwitchesStatusAndKeepsReason()
    {
        LiveInputState state = new();
        state.SetStatus(RecordingStatus.Running);

        state.SetPaused(true, "锁屏或睡眠");
        Assert.True(state.IsPaused);
        Assert.Equal(RecordingStatus.Paused, state.Status);
        Assert.Equal("锁屏或睡眠", state.StatusMessage);
        Assert.Equal("锁屏或睡眠", state.StatusDetail);

        state.SetPaused(false);
        Assert.False(state.IsPaused);
        Assert.Equal(RecordingStatus.Running, state.Status);
        Assert.Null(state.StatusMessage);
        Assert.Equal("正在后台记录键鼠活动", state.StatusDetail);
    }

    [Fact]
    public void SetRunning_WithPauseReason_MarksPaused()
    {
        LiveInputState state = new();
        state.SetRunning(true, "系统锁屏");
        Assert.True(state.IsPaused);
        Assert.Equal(RecordingStatus.Paused, state.Status);
        Assert.Equal("系统锁屏", state.StatusDetail);

        state.SetRunning(false, null);
        Assert.False(state.IsPaused);
        Assert.Equal(RecordingStatus.Running, state.Status);
    }

    [Fact]
    public void Counters_AccumulateAbsoluteWheelAndIgnoreInvalidInput()
    {
        LiveInputState state = new();
        state.SeedToday(0, 0, 0, 0);

        state.RecordKeyPress();
        state.RecordKeyPress();
        state.RecordMouseClick();
        state.RecordWheel(-3);
        state.RecordWheel(2);
        state.RecordWheel(0);
        state.RecordMove(12.5);
        state.RecordMove(-5);
        state.RecordMove(0);

        TodayCounters snapshot = state.Snapshot();
        Assert.Equal(2, snapshot.Keys);
        Assert.Equal(1, snapshot.Clicks);
        Assert.Equal(5, snapshot.WheelSteps);
        Assert.Equal(12.5, snapshot.DistancePx, 6);
    }

    [Fact]
    public void SeedToday_ReplacesCounters()
    {
        LiveInputState state = new();
        state.RecordKeyPress();
        state.SeedToday(3421, 1680, 512, 2_180_000);
        TodayCounters snapshot = state.Snapshot();
        Assert.Equal(3421, snapshot.Keys);
        Assert.Equal(1680, snapshot.Clicks);
        Assert.Equal(512, snapshot.WheelSteps);
        Assert.Equal(2_180_000, snapshot.DistancePx, 6);
    }

    [Fact]
    public void NotifyKeyState_RaisesKeyStateChanged()
    {
        LiveInputState state = new();
        List<(KeyCode Key, bool Pressed)> events = [];
        state.KeyStateChanged += (key, pressed) => events.Add((key, pressed));
        state.NotifyKeyState(KeyCode.VcA, true);
        state.NotifyKeyState(KeyCode.VcA, false);
        Assert.Equal(new[] { (KeyCode.VcA, true), (KeyCode.VcA, false) }, events);
    }

    [Fact]
    public void HeldSnapshots_TrackPressedKeysAndButtons()
    {
        LiveInputState state = new();
        Assert.Empty(state.HeldKeys());
        Assert.Empty(state.HeldButtons());

        state.NotifyKeyState(KeyCode.VcW, true);
        state.NotifyKeyState(KeyCode.VcA, true);
        state.NotifyKeyState(KeyCode.VcW, true);
        state.NotifyKeyState(KeyCode.VcW, false);
        state.NotifyKeyState(KeyCode.VcW, false);
        state.NotifyMouseButton(MouseButton.Button1, true);
        state.NotifyMouseButton(MouseButton.Button2, true);
        state.NotifyMouseButton(MouseButton.Button1, false);

        KeyCode[] keys = state.HeldKeys();
        Assert.Single(keys);
        Assert.Equal(KeyCode.VcA, keys[0]);
        MouseButton[] buttons = state.HeldButtons();
        Assert.Single(buttons);
        Assert.Equal(MouseButton.Button2, buttons[0]);

        state.NotifyKeyState(KeyCode.VcA, false);
        state.NotifyMouseButton(MouseButton.Button2, false);
        Assert.Empty(state.HeldKeys());
        Assert.Empty(state.HeldButtons());
    }

    [Fact]
    public void NotifyWheel_RaisesWheelScrolledIgnoringZero()
    {
        LiveInputState state = new();
        List<int> steps = [];
        state.WheelScrolled += steps.Add;

        state.NotifyWheel(0);
        Assert.Empty(steps);

        state.NotifyWheel(2);
        state.NotifyWheel(-3);
        Assert.Equal(new[] { 2, -3 }, steps);
    }

    [Fact]
    public void Pointer_UnknownUntilUpdated_ThenRoundTripsExtremeCoordinates()
    {
        LiveInputState state = new();
        Assert.False(state.TryGetPointer(out int x, out int y));
        Assert.Equal(0, x);
        Assert.Equal(0, y);

        state.UpdatePointer(-1280, 720);
        Assert.True(state.TryGetPointer(out x, out y));
        Assert.Equal(-1280, x);
        Assert.Equal(720, y);

        state.UpdatePointer(3795, -845);
        Assert.True(state.TryGetPointer(out x, out y));
        Assert.Equal(3795, x);
        Assert.Equal(-845, y);

        state.UpdatePointer(int.MaxValue, int.MinValue);
        Assert.True(state.TryGetPointer(out x, out y));
        Assert.Equal(int.MaxValue, x);
        Assert.Equal(int.MinValue, y);
    }

    [Fact]
    public void SetDispatcher_RoutesEventsThroughCustomDispatcher()
    {
        LiveInputState state = new();
        List<System.Action> queue = [];
        state.SetDispatcher(action => queue.Add(action));
        state.SetStatus(RecordingStatus.Running);
        Assert.Single(queue);
        state.SetStatus(RecordingStatus.Paused);
        Assert.Equal(2, queue.Count);
        Assert.Equal(RecordingStatus.Paused, state.Status);
        foreach (System.Action action in queue) action();
    }
}
