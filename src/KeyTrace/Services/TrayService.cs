using AwAUI.Graphics;
using AwAUI.Platform;
using KeyTrace.Native;

namespace KeyTrace.Services;

public sealed record TrayCallbacks(
    Action<Action> Post,
    Action<string?> OpenPage,
    Action TogglePause,
    Action OpenDataDir,
    Action Exit);

/// <summary>系统托盘图标与自绘菜单：图标随记录状态变色，单击唤出托盘菜单。</summary>
public sealed class TrayService : IDisposable
{
    readonly TrayIcon _icon;
    readonly TrayMenuHost _menu;
    readonly LiveInputState _live;
    readonly TrayCallbacks _callbacks;
    readonly Dictionary<(AppIconState State, bool Template), Bitmap> _icons = [];
    (AppIconState State, bool Template)? _applied;
    string? _lastTooltip;
    bool _disposed;

    TrayService(TrayIcon icon, PlatformBackend platform, LiveInputState live, TrayCallbacks callbacks)
    {
        _icon = icon;
        _live = live;
        _callbacks = callbacks;
        _menu = new TrayMenuHost(callbacks, platform);

        ApplyIcon(AppIconState.Active);
        _icon.Clicked += OnIconClicked;
        _icon.IsVisible = true;

        _live.StatusChanged += Refresh;
        AppServices.Tick += Refresh;
        AppServices.Prefs.Changed += OnPrefsChanged;
        Refresh();
    }

    public static TrayService? TryCreate(PlatformBackend platform, LiveInputState live, TrayCallbacks callbacks)
    {
        TrayIconProvider? provider = platform.GetService<TrayIconProvider>();
        if (provider is null) return null;
        try
        {
            // macOS 的 AwAUI 内置 NSStatusItem 在 macOS 26 上偶发不显示，改用同事件模型的本地状态栏实现
            TrayIcon icon = OperatingSystem.IsMacOS() ? new MacStatusTrayIcon() : provider.Create();
            return new TrayService(icon, platform, live, callbacks);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Tray icon is unavailable: " + ex.Message);
            return null;
        }
    }

    void OnIconClicked()
    {
        if (_disposed) return;
        _callbacks.Post(() =>
        {
            if (_disposed) return;
            // 菜单刚因点击托盘图标或其他位置而关闭：这次点击用于收起菜单，不再重新展开
            if (_menu.WasRecentlyDismissed) return;
            try
            {
                _menu.Toggle();
            }
            catch (Exception ex)
            {
                AppLog.Warn("Tray menu failed: " + ex.Message);
            }
        });
    }

    void ApplyIcon(AppIconState state)
    {
        // 单色模板图标只有 macOS 菜单栏支持
        MacStatusTrayIcon? mac = _icon as MacStatusTrayIcon;
        var wanted = (state, Template: mac is not null && AppServices.Prefs.SystemTrayIcon);
        if (_applied == wanted) return;
        _applied = wanted;
        if (!_icons.TryGetValue(wanted, out Bitmap? bitmap))
        {
            bitmap = wanted.Template ? AppIconFactory.CreateTemplateTrayIcon(state) : AppIconFactory.CreateTrayIcon(state);
            _icons[wanted] = bitmap;
        }
        if (mac is not null) mac.IsTemplate = wanted.Template;
        _icon.Icon = bitmap;
    }

    void OnPrefsChanged() => _callbacks.Post(Refresh);

    /// <summary>按实时状态更新图标与悬停提示（UI 线程）；内容未变时不触碰系统托盘。</summary>
    void Refresh()
    {
        if (_disposed) return;
        ApplyIcon(_live.Status switch
        {
            RecordingStatus.Paused => AppIconState.Paused,
            RecordingStatus.NoPermission or RecordingStatus.Error => AppIconState.Warning,
            _ => AppIconState.Active,
        });

        TodayCounters today = _live.Snapshot();
        string tooltip = $"{AppConstants.AppName} · {_live.StatusTitle} · 今日 {Fmt.Num(today.Keys)} 键 / {Fmt.Num(today.Clicks)} 击";
        if (tooltip == _lastTooltip) return;
        _lastTooltip = tooltip;
        _icon.ToolTip = tooltip;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _live.StatusChanged -= Refresh;
        AppServices.Tick -= Refresh;
        AppServices.Prefs.Changed -= OnPrefsChanged;
        _icon.Clicked -= OnIconClicked;
        _menu.Dispose();
        _icon.IsVisible = false;
        _icon.Dispose();
        foreach (Bitmap bitmap in _icons.Values) bitmap.Dispose();
        _icons.Clear();
    }
}
