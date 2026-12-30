using System.Globalization;
using System.Runtime.InteropServices;
using AwAUI;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;
using KeyTrace.Views.Components;

namespace KeyTrace.Views;

public sealed record ThemeCard(string Value, string Label, string Desc);

public sealed record SettingsTab(string Id, string Label, SvgDocument Icon);

public partial class SettingsPage
{
    static readonly KtChipOption[] s_retentionOptions =
    [
        new("Days30", "30 天"),
        new("Days90", "90 天"),
        new("Days180", "180 天"),
        new("Days365", "365 天"),
        new("Forever", "永久"),
    ];

    static readonly ThemeCard[] s_themeCards =
    [
        new("Light", "浅色", "明亮清爽"),
        new("Dark", "深色", "专注夜间"),
        new("System", "跟随系统", "自动切换"),
    ];

    static readonly int[] s_idlePresets = [1, 3, 5, 10, 15, 30];

    static readonly IReadOnlyList<SettingsTab> s_tabs =
    [
        new("general", "启动与托盘", AppIcons.Power),
        new("record", "记录", AppIcons.Sliders),
        new("privacy", "隐私", AppIcons.Shield),
        new("look", "外观", AppIcons.Palette),
        new("data", "数据", AppIcons.Database),
        new("about", "关于", AppIcons.Info),
    ];

    readonly State<string> _tab = new("general");
    readonly State<int> _prefsRev = new(0);
    readonly State<int> _liveRev = new(0);
    readonly State<bool> _autoStart = new(false);
    readonly State<StorageInfo?> _storage = new((StorageInfo?)null);
    readonly State<bool> _storageLoading = new(true);
    readonly State<int> _clearStep = new(0);
    readonly State<bool> _clearBusy = new(false);
    readonly State<(string? Text, KtTone Tone)> _notice = new((null, KtTone.Info));
    readonly State<int> _hotkeyUiRev = new(0);
    readonly State<string> _excludedInput = new("");
    readonly State<int> _captureCount = new(0);
    readonly State<int> _restoreStep = new(0);
    readonly State<bool> _ioBusy = new(false);
    readonly Ref<Element> _hotkeyRef = new();
    readonly Ref<Element> _pageRef = new();

    bool _hotkeyCapturing;
    string? _hotkeyCaptureHint;
    int _captureToken;
    int _ioLock;

    protected override void OnMount()
    {
        base.OnMount();
        AppServices.Prefs.Changed += OnPrefsChanged;
        AppServices.Live.StatusChanged += OnLiveStatusChanged;
        _ = LoadStateAsync();
    }

    protected override void OnUnmount()
    {
        AppServices.Prefs.Changed -= OnPrefsChanged;
        AppServices.Live.StatusChanged -= OnLiveStatusChanged;
        Interlocked.Increment(ref _captureToken);
        EndHotkeyCapture();
        base.OnUnmount();
    }

    void OnPrefsChanged() => AppServices.Post(() =>
    {
        _prefsRev.Value++;
        if (!_hotkeyCapturing) _hotkeyCaptureHint = null;
    });

    void OnLiveStatusChanged() => _liveRev.Value++;

    AppPreferences Prefs
    {
        get
        {
            _ = _prefsRev.Value;
            return AppServices.Prefs;
        }
    }

    LiveInputState Live
    {
        get
        {
            _ = _liveRev.Value;
            return AppServices.Live;
        }
    }

    bool SilentStart => Prefs.SilentStart;

    bool Animations => Prefs.Animations;

    bool CloseToTray => Prefs.CloseToTray;

    bool SystemTrayIcon => Prefs.SystemTrayIcon;

    bool RecordKeyboard => Prefs.RecordKeyboard;

    bool RecordMouse => Prefs.RecordMouse;

    int IdleGapMinutes => Prefs.IdleGapMinutes;

    ThemeMode CurrentTheme => Prefs.Theme;

    RetentionOption CurrentRetention => Prefs.Retention;

    bool IsPausedNow => Live.IsPaused;

    bool CanToggleRecording => Live.CanTogglePause;

    string PauseDesc => Live.Status switch
    {
        RecordingStatus.Paused => "记录已暂停，期间的键鼠操作不会被统计",
        RecordingStatus.Running => "打开后临时暂停全局键鼠监听，再次关闭即可继续记录",
        _ => Live.StatusDetail,
    };

    void SetNotice(string? text, KtTone tone = KtTone.Info) => _notice.Value = (text, tone);

    void DismissNotice() => SetNotice(null);

    void OnAutoStartChanged(bool value)
    {
        if (StartupRegistration.SetEnabled(value))
        {
            _autoStart.Value = value;
            SetNotice(value ? "已开启开机自启动" : "已关闭开机自启动", KtTone.Success);
        }
        else
        {
            SetNotice("修改开机自启动失败，请检查系统权限", KtTone.Danger);
        }
    }

    void OnSilentStartChanged(bool value) => AppServices.Prefs.SetSilentStart(value);

    void SelectTab(string id)
    {
        if (_tab.Peek() == id) return;
        _tab.Value = id;
        // 目录固定在左侧，换栏目时从头开始看
        _pageRef.Current?.GetScrollContainer()?.JumpTo(new Point(0, 0));
    }

    // ---------- 界面缩放 ----------

    IReadOnlyList<int> ScaleSteps => UiScale.Available(UiScale.WorkAreaOf(HostWindow));

    IReadOnlyList<KtChipOption> ScaleOptions => [.. ScaleSteps.Select(step => new KtChipOption(step.ToString(CultureInfo.InvariantCulture), $"{step}%"))];

    string ScaleValue => UiScale.Effective(Prefs.UiScale, UiScale.WorkAreaOf(HostWindow)).ToString(CultureInfo.InvariantCulture);

    string ScaleDesc
    {
        get
        {
            string text = $"调整文字与控件的整体大小，也可以按 {Hotkeys.PrimaryModifierLabel} 加 +、−、0";
            return ScaleSteps.Count < UiScale.Steps.Count ? $"{text}；当前屏幕最大可用 {ScaleSteps[^1]}%" : text;
        }
    }

    void OnScaleChanged(string value) => AppServices.Prefs.SetUiScale(int.Parse(value, CultureInfo.InvariantCulture));

    void OnAnimationsChanged(bool value) => AppServices.Prefs.SetAnimations(value);

    void OnCloseToTrayChanged(bool value) => AppServices.Prefs.SetCloseToTray(value);

    void OnSystemTrayIconChanged(bool value) => AppServices.Prefs.SetSystemTrayIcon(value);

    void OnRecordKeyboardChanged(bool value)
    {
        if (AppServices.Prefs.RecordKeyboard == value) return;
        AppServices.Prefs.SetRecordKeyboard(value);
        SetNotice(value ? "已开启键盘记录" : "已关闭键盘记录，键盘事件将不再写入数据库");
    }

    void OnRecordMouseChanged(bool value)
    {
        if (AppServices.Prefs.RecordMouse == value) return;
        AppServices.Prefs.SetRecordMouse(value);
        SetNotice(value ? "已开启鼠标记录" : "已关闭鼠标记录，点击、滚轮与移动距离将不再写入数据库");
    }

    void SelectIdleGap(int minutes)
    {
        if (IdleGapMinutes == minutes) return;
        AppServices.Prefs.SetIdleGapMinutes(minutes);
        SetNotice($"空闲阈值已调整为 {minutes} 分钟");
    }

    IReadOnlyList<KtChipOption> IdleOptions
    {
        get
        {
            int current = IdleGapMinutes;
            List<KtChipOption> options = [];
            bool added = false;
            foreach (int minutes in s_idlePresets)
            {
                if (!added && current < minutes && current != 0)
                {
                    options.Add(new KtChipOption(current.ToString(CultureInfo.InvariantCulture), $"{current} 分钟"));
                    added = true;
                }
                options.Add(new KtChipOption(minutes.ToString(CultureInfo.InvariantCulture), $"{minutes} 分钟"));
                if (minutes == current) added = true;
            }
            if (!added) options.Add(new KtChipOption(current.ToString(CultureInfo.InvariantCulture), $"{current} 分钟"));
            return options;
        }
    }

    string IdleValue => IdleGapMinutes.ToString(CultureInfo.InvariantCulture);

    void OnIdleValueChanged(string value)
    {
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes) && minutes > 0)
            SelectIdleGap(minutes);
    }

    void OnPauseChanged(bool paused)
    {
        if (!CanToggleRecording) return;
        if (AppServices.Live.IsPaused != paused) AppServices.RequestPause(paused);
    }

    // ---------- 全局快捷键 ----------

    string HotkeyText
    {
        get
        {
            string saved = Prefs.Hotkey;
            if (string.IsNullOrWhiteSpace(saved)) return "";
            return Hotkeys.FormatText(saved) ?? saved;
        }
    }

    bool HotkeyDisabled => string.IsNullOrWhiteSpace(Prefs.Hotkey);

    IReadOnlyList<string> HotkeyParts
    {
        get
        {
            string text = HotkeyText;
            return text.Length == 0 ? [] : text.Split(" + ", StringSplitOptions.RemoveEmptyEntries);
        }
    }

    bool HotkeyCapturing
    {
        get
        {
            _ = _hotkeyUiRev.Value;
            return _hotkeyCapturing;
        }
    }

    string HotkeyCaptureText()
    {
        _ = _hotkeyUiRev.Value;
        return _hotkeyCaptureHint ?? "请按下新的组合键…";
    }

    string HotkeyDesc()
    {
        if (HotkeyCapturing) return $"正在录制：按下包含 Ctrl / {Hotkeys.AltModifierLabel} / Shift / {Hotkeys.MetaModifierLabel} 的组合键，按 Esc 取消";
        if (HotkeyDisabled) return "全局快捷键已禁用，仍可在“暂停记录”开关、主界面按钮或托盘中切换记录状态";
        return "在系统任意界面按下即可切换暂停 / 继续记录；点击下方快捷键区域可重新录制";
    }

    string HotkeyBoxClass()
    {
        if (HotkeyCapturing) return "kt-hotkey-box is-capturing";
        return HotkeyDisabled ? "kt-hotkey-box is-disabled" : "kt-hotkey-box";
    }

    string HotkeyValueClass()
    {
        if (HotkeyCapturing)
        {
            return HotkeyCaptureText().StartsWith("请按下新的", StringComparison.Ordinal)
                ? "kt-text-strong kt-text-accent"
                : "kt-text-strong kt-text-danger";
        }
        return HotkeyDisabled ? "kt-text-muted" : "kt-text-strong";
    }

    string HotkeyValueText()
    {
        if (HotkeyCapturing) return HotkeyCaptureText();
        return HotkeyDisabled ? "未设置快捷键" : HotkeyText;
    }

    string HotkeyActionText() => HotkeyCapturing ? "取消录制" : HotkeyDisabled ? "启用快捷键" : "重新录制";

    string HotkeyBoxSubText()
    {
        if (HotkeyCapturing) return "按下组合键后立即保存，Esc 取消";
        if (HotkeyDisabled) return "点击此处按下新的组合键以启用";
        return HotkeyStateSummary() + " · 点击此处重新录制";
    }

    string HotkeyStateSummary()
    {
        _ = _prefsRev.Value;
        if (!AppServices.HotkeySupported) return "当前平台不支持全局快捷键注册";
        if (AppServices.HotkeyRegistered) return "注册成功，可随时切换记录状态";
        return AppServices.HotkeyFailure switch
        {
            HotkeyFailureKind.UnsupportedKey => "当前按键在该平台不支持注册，请更换其他主键",
            HotkeyFailureKind.Invalid => "快捷键配置无效，请重新录制",
            _ => "注册失败：组合可能已被其他程序占用，请更换",
        };
    }

    void OnHotkeyBoxClick()
    {
        if (_hotkeyCapturing)
        {
            EndHotkeyCapture();
            return;
        }
        BeginHotkeyCapture();
    }

    void BeginHotkeyCapture()
    {
        AppHost.SuspendHotkey();
        _hotkeyCapturing = true;
        _hotkeyCaptureHint = null;
        _hotkeyUiRev.Value++;
        AppServices.Post(() => _hotkeyRef.Current?.Focus());
    }

    /// <summary>结束录制；<paramref name="gesture"/> 非 null 时保存为新的快捷键。</summary>
    void EndHotkeyCapture(string? gesture = null)
    {
        if (!_hotkeyCapturing) return;
        _hotkeyCapturing = false;
        _hotkeyCaptureHint = null;
        if (gesture is not null) AppServices.Prefs.SetHotkey(gesture);
        AppHost.ResumeHotkey();
        _hotkeyUiRev.Value++;
        _prefsRev.Value++;
    }

    void OnHotkeyBlur(FocusEvent e)
    {
        EndHotkeyCapture();
    }

    static bool IsModifierOnlyKey(PhysicalKey key) => key is PhysicalKey.ShiftLeft or PhysicalKey.ShiftRight
        or PhysicalKey.ControlLeft or PhysicalKey.ControlRight
        or PhysicalKey.AltLeft or PhysicalKey.AltRight
        or PhysicalKey.MetaLeft or PhysicalKey.MetaRight;

    void OnHotkeyKeyDown(KeyEvent e)
    {
        PhysicalKey key = e.PhysicalKey;
        if (!_hotkeyCapturing)
        {
            // 录制区域需要接收任意组合键，不能用 <button>，因此自行处理键盘激活
            if (!e.IsRepeat && e.Modifiers == KeyModifiers.None && key is (PhysicalKey.Enter or PhysicalKey.Space))
            {
                e.PreventDefault();
                BeginHotkeyCapture();
            }
            return;
        }
        e.PreventDefault();
        if (e.IsRepeat) return;
        if (IsModifierOnlyKey(key))
        {
            _hotkeyCaptureHint = "继续按住修饰键，再按下主键（Esc 取消）";
            _hotkeyUiRev.Value++;
            return;
        }
        if (key == PhysicalKey.Escape && e.Modifiers == KeyModifiers.None)
        {
            EndHotkeyCapture();
            return;
        }
        if (Hotkeys.TryFromKeyEvent(key, e.Modifiers, out GlobalHotKeyGesture gesture))
        {
            EndHotkeyCapture(gesture.ToString());
            SetNotice($"快捷键已保存为 {Hotkeys.Format(gesture)}", KtTone.Success);
            return;
        }
        _hotkeyCaptureHint = e.Modifiers == KeyModifiers.None
            ? $"需要同时按住 Ctrl / {Hotkeys.AltModifierLabel} / Shift / {Hotkeys.MetaModifierLabel} 中的至少一个修饰键"
            : "该按键不支持作为全局快捷键主键，请换一个按键";
        _hotkeyUiRev.Value++;
    }

    void ResetHotkeyToDefault()
    {
        EndHotkeyCapture();
        if (AppServices.Prefs.Hotkey == Hotkeys.DefaultGestureText)
        {
            SetNotice("当前已是默认快捷键 " + (Hotkeys.FormatText(Hotkeys.DefaultGestureText) ?? Hotkeys.DefaultGestureText));
            return;
        }
        AppServices.Prefs.SetHotkey(Hotkeys.DefaultGestureText);
        SetNotice("已恢复默认快捷键 " + (Hotkeys.FormatText(Hotkeys.DefaultGestureText) ?? Hotkeys.DefaultGestureText), KtTone.Success);
    }

    void DisableHotkey()
    {
        if (_hotkeyCapturing)
        {
            EndHotkeyCapture();
            return;
        }
        if (HotkeyDisabled)
        {
            SetNotice("全局快捷键已处于禁用状态");
            return;
        }
        AppServices.Prefs.SetHotkey("");
        SetNotice("全局快捷键已禁用");
    }

    KtTone HotkeyBadgeTone
    {
        get
        {
            _ = _prefsRev.Value;
            if (HotkeyDisabled) return KtTone.Neutral;
            if (!AppServices.HotkeySupported) return KtTone.Warning;
            if (AppServices.HotkeyRegistered) return KtTone.Success;
            return AppServices.HotkeyFailure is HotkeyFailureKind.UnsupportedKey or HotkeyFailureKind.Invalid
                ? KtTone.Warning
                : KtTone.Danger;
        }
    }

    string HotkeyBadgeText()
    {
        if (HotkeyDisabled) return "已禁用";
        if (!AppServices.HotkeySupported) return "平台不支持";
        if (AppServices.HotkeyRegistered) return "已生效";
        return AppServices.HotkeyFailure switch
        {
            HotkeyFailureKind.UnsupportedKey => "按键不支持",
            HotkeyFailureKind.Invalid => "配置无效",
            _ => "注册失败 / 已被占用",
        };
    }

    // ---------- 输入监听权限（macOS 辅助功能 / Linux 输入设备）----------

    bool PermissionMissing => Live.Status == RecordingStatus.NoPermission;

    string PermissionDetail => Live.StatusMessage is { Length: > 0 } detail ? detail : PlatformPermission.HookPermissionMessage;

    string PermissionTitle => LinuxInputAccess.IsRequired ? "需要读取键盘和鼠标的权限" : "需要辅助功能权限";

    string PermissionAction => LinuxInputAccess.IsRequired ? "授权" : "打开系统设置";

    void OnOpenPermissionSettings()
    {
        if (LinuxInputAccess.IsRequired)
        {
            _ = GrantInputAccessAsync();
            return;
        }
        PlatformPermission.RequestHookPermission();
        PlatformPermission.OpenHookSettings();
        SetNotice("请在系统设置的“隐私与安全性 → 辅助功能”中允许 KeyTrace，授权后会自动开始记录");
    }

    async Task GrantInputAccessAsync()
    {
        SetNotice("请在系统弹出的密码框中确认授权");
        switch (await LinuxInputAccess.GrantAsync())
        {
            case InputGrantResult.Granted:
                OnRecheckPermission();
                break;
            case InputGrantResult.Cancelled:
                SetNotice("已取消授权", KtTone.Warning);
                break;
            case InputGrantResult.Unavailable:
                SetNotice("找不到授权脚本，请使用 .deb 安装包安装 KeyTrace", KtTone.Danger);
                break;
            default:
                SetNotice("授权失败，可在终端执行：sudo /usr/lib/keytrace/input-access grant", KtTone.Danger);
                break;
        }
    }

    void OnRecheckPermission()
    {
        if (AppHost.RecheckHookPermission(prompt: false))
            SetNotice("已获得权限，开始记录", KtTone.Success);
        else
            SetNotice("尚未获得权限：" + PlatformPermission.HookPermissionMessage, KtTone.Warning);
    }

    // ---------- 排除应用 ----------

    IReadOnlyList<string> ExcludedApps => Prefs.ExcludedApps;

    string ExcludedInput => _excludedInput.Value;

    void OnExcludedInputChanged(string text) => _excludedInput.Value = text ?? "";

    void OnExcludedSubmit(string text) => AddExcluded();

    void AddExcluded()
    {
        string raw = _excludedInput.Value.Trim();
        if (raw.Length == 0)
        {
            SetNotice("请输入要排除的进程名，例如 chrome.exe", KtTone.Warning);
            return;
        }
        string name = AppPreferences.NormalizeAppName(raw);
        if (AppServices.Prefs.AddExcludedApp(name))
        {
            _excludedInput.Value = "";
            SetNotice($"已将 {name} 加入排除列表，切到该应用时自动暂停记录", KtTone.Success);
        }
        else
        {
            SetNotice($"{name} 已在排除列表中");
        }
    }

    void RemoveExcluded(string name)
    {
        AppServices.Prefs.RemoveExcludedApp(name);
        SetNotice($"已从排除列表移除 {name}");
    }

    string CaptureButtonClass => "kt-btn kt-btn-sm " + (!AppServices.IsDemo && _captureCount.Value > 0 ? "kt-btn-primary" : "kt-btn-secondary");

    string CaptureButtonText()
    {
        int count = _captureCount.Value;
        return count > 0 ? $"等待切换… {count} 秒" : "捕获前台应用";
    }

    string ExcludedHint()
    {
        if (!AppServices.ExcludedAppsSupported) return "排除应用当前仅支持 Windows 系统。";
        int count = _captureCount.Value;
        if (count > 0) return $"请在 {count} 秒内切换到要排除的应用窗口，倒计时结束后自动读取其进程名并添加；再次点击按钮可取消";
        return "添加后立即生效，无需重启应用；点击“捕获前台应用”后 3 秒会自动读取当前前台窗口的进程名。";
    }

    void OnCaptureForeground()
    {
        if (AppServices.IsDemo)
        {
            SetNotice("演示模式无法读取前台窗口进程名", KtTone.Warning);
            return;
        }
        if (_captureCount.Value > 0)
        {
            CancelForegroundCapture();
            SetNotice("已取消捕获前台应用");
            return;
        }
        int token = Interlocked.Increment(ref _captureToken);
        _captureCount.Value = 3;
        _ = CaptureForegroundAsync(token);
    }

    void CancelForegroundCapture()
    {
        Interlocked.Increment(ref _captureToken);
        _captureCount.Value = 0;
    }

    async Task CaptureForegroundAsync(int token)
    {
        try
        {
            for (int i = 3; i >= 1; i--)
            {
                if (i != 3)
                {
                    AppServices.Post(() =>
                    {
                        if (token == Volatile.Read(ref _captureToken)) _captureCount.Value = i;
                    });
                }
                await Task.Delay(1000);
                if (token != Volatile.Read(ref _captureToken)) return;
            }
            ForegroundApp.InvalidateCache();
            string? name = ForegroundApp.GetForegroundProcessName();
            AppServices.Post(() =>
            {
                if (token != Volatile.Read(ref _captureToken)) return;
                _captureCount.Value = 0;
                if (string.IsNullOrWhiteSpace(name))
                {
                    SetNotice("无法读取当前前台应用的进程名", KtTone.Warning);
                    return;
                }
                string normalized = AppPreferences.NormalizeAppName(name);
                if (AppServices.Prefs.AddExcludedApp(normalized))
                    SetNotice($"已捕获并添加 {normalized}，切到该应用时自动暂停记录", KtTone.Success);
                else
                    SetNotice($"{normalized} 已在排除列表中");
            });
        }
        catch (Exception ex)
        {
            AppLog.Warn("Capturing foreground app failed: " + ex.Message);
            AppServices.Post(() =>
            {
                if (token != Volatile.Read(ref _captureToken)) return;
                _captureCount.Value = 0;
                SetNotice("捕获前台应用失败", KtTone.Danger);
            });
        }
    }

    // ---------- 外观 / 保留时长 ----------

    void SelectTheme(ThemeMode mode)
    {
        if (CurrentTheme != mode) AppServices.Prefs.SetTheme(mode);
    }

    void SelectRetention(RetentionOption option)
    {
        if (CurrentRetention != option) AppServices.Prefs.SetRetention(option);
    }

    IReadOnlyList<ThemeCard> ThemeCards => s_themeCards;

    string ThemeValue => CurrentTheme.ToString();

    bool IsThemeSelected(string value) => ThemeValue == value;

    string ThemeCardClass(ThemeCard card) => IsThemeSelected(card.Value)
        ? "kt-theme-card is-selected"
        : "kt-theme-card";

    static SvgDocument ThemeIcon(string value) => value switch
    {
        "Light" => AppIcons.Sun,
        "Dark" => AppIcons.Moon,
        _ => AppIcons.Monitor,
    };

    static string[] ThemePreviewTones(string value) => value switch
    {
        "System" => ["light", "dark"],
        "Dark" => ["dark"],
        _ => ["light"],
    };

    void OnThemeValueChanged(string value)
    {
        if (Enum.TryParse(value, out ThemeMode mode)) SelectTheme(mode);
    }

    IReadOnlyList<KtChipOption> RetentionOptions => s_retentionOptions;

    string RetentionValue => CurrentRetention.ToString();

    void OnRetentionValueChanged(string value)
    {
        if (Enum.TryParse(value, out RetentionOption option)) SelectRetention(option);
    }

    // ---------- 存储与导出备份 ----------

    void OpenDataDir()
    {
        if (AppServices.IsDemo) return;
        AppHost.OpenDataDir();
    }

    static void OpenUrl(string url)
    {
        if (!AppServices.IsDemo) AppHost.OpenUrl(url);
    }

    bool IoAvailable => !AppServices.IsDemo && AppServices.Storage is not null && AppServices.StorageProvider is not null;

    bool IoBusy => _ioBusy.Value;

    bool IoDisabled => !IoAvailable || IoBusy;

    string RestoreButtonClass => "kt-btn kt-btn-sm " + (_restoreStep.Value != 0 ? "kt-btn-danger kt-btn-solid" : "kt-btn-secondary");

    string RestoreButtonText()
    {
        return _restoreStep.Value != 0 ? "确认恢复…" : "恢复备份…";
    }

    string RangeLabel => AppServices.Range.Current.Label;

    void DisarmRestore()
    {
        if (_restoreStep.Value != 0) _restoreStep.Value = 0;
    }

    static FilePickerOptions PickerOptions(string title, string extension, string typeName, string mime, string? fileName = null)
    {
        FilePickerFileType type = new(typeName);
        type.Patterns.Add("*" + extension);
        type.MimeTypes.Add(mime);
        FilePickerOptions options = new() { Title = title, DefaultExtension = extension };
        if (fileName is not null)
            options.SuggestedFileName = $"KeyTrace-{fileName}-{DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture)}{extension}";
        options.FileTypes.Add(type);
        return options;
    }

    static FilePickerOptions DatabaseOptions(string title, string? fileName = null)
        => PickerOptions(title, ".db", "KeyTrace 数据库备份", "application/x-sqlite3", fileName);

    /// <summary>选择文件并执行一次导出 / 备份 / 恢复；同一时间只允许一个操作。</summary>
    /// <param name="action">动作名称，用于进度与失败提示。</param>
    /// <param name="work">执行实际工作并返回完成提示。</param>
    async Task RunFileOperationAsync(string action, FilePickerOptions options, bool open, Func<StorageService, StorageFile, Task<string>> work)
    {
        if (AppServices.Storage is not { } storage || AppServices.StorageProvider is not { } provider) return;
        if (Interlocked.CompareExchange(ref _ioLock, 1, 0) != 0) return;
        try
        {
            StorageFile? file = open ? await provider.OpenFileAsync(options) : await provider.SaveFileAsync(options);
            if (file is null) return;
            if (storage.IsDatabaseFile(file.Path))
            {
                AppServices.Post(() => SetNotice($"{action}失败：不能选择正在使用的数据库文件，请换一个文件", KtTone.Danger));
                return;
            }
            AppServices.Post(() =>
            {
                _ioBusy.Value = true;
                SetNotice($"正在{action}…");
            });
            string done = await work(storage, file);
            AppServices.Post(() => SetNotice($"{done}：{file.Name}", KtTone.Success));
        }
        catch (Exception ex)
        {
            AppLog.Error($"File operation failed: {action}", ex);
            AppServices.Post(() => SetNotice($"{action}失败：{ex.Message}", KtTone.Danger));
        }
        finally
        {
            Interlocked.Exchange(ref _ioLock, 0);
            AppServices.Post(() => _ioBusy.Value = false);
        }
    }

    void ExportSummary(bool json)
    {
        DisarmRestore();
        FilePickerOptions options = json
            ? PickerOptions("导出完整统计 JSON", ".json", "JSON 文件", "application/json", "full")
            : PickerOptions("导出汇总统计 CSV", ".csv", "CSV 文件", "text/csv", "summary");
        _ = RunFileOperationAsync("导出统计报表", options, open: false, async (_, file) =>
        {
            StatsSnapshot snapshot = await AppServices.Stats.QueryAsync(AppServices.Range.Current, AppServices.Prefs.IdleGapMinutes);
            await (json ? ExportService.ExportJsonAsync(file.Path, snapshot) : ExportService.ExportSummaryCsvAsync(file.Path, snapshot));
            return json ? "已导出 JSON" : "已导出 CSV";
        });
    }

    void ExportEvents()
    {
        DisarmRestore();
        _ = RunFileOperationAsync("导出事件明细", PickerOptions("导出原始事件 CSV", ".csv", "CSV 文件", "text/csv", "events"), open: false, async (storage, file) =>
        {
            RangeSelection range = AppServices.Range.Current;
            EventQuery query = new() { StartLocal = range.StartLocal, EndLocalExclusive = range.EndLocalExclusive };
            int rows = await ExportService.ExportEventsCsvAsync(storage, query, file.Path);
            return $"已导出 {Fmt.Num(rows)} 条事件";
        });
    }

    void Backup()
    {
        DisarmRestore();
        _ = RunFileOperationAsync("备份数据库", DatabaseOptions("备份数据库", "backup"), open: false, async (storage, file) =>
        {
            await storage.BackupToAsync(file.Path);
            return "已备份数据库";
        });
    }

    void OnRestoreClick()
    {
        if (_restoreStep.Value == 0)
        {
            _restoreStep.Value = 1;
            _clearStep.Value = 0;
            SetNotice("再次点击“确认恢复”并选择备份文件。恢复会覆盖当前全部数据，且无法撤销。", KtTone.Warning);
            return;
        }
        _restoreStep.Value = 0;
        _ = RestoreAsync();
    }

    async Task RestoreAsync()
    {
        await RunFileOperationAsync("恢复备份", DatabaseOptions("选择备份文件"), open: true, async (storage, file) =>
        {
            await AppHost.ChangeHistoryAsync(() => storage.RestoreFromAsync(file.Path));
            return "已从备份恢复";
        });
        await LoadStorageAsync();
    }

    void OnClearClick()
    {
        if (_clearBusy.Value) return;
        DisarmRestore();
        if (_clearStep.Value == 0)
        {
            _clearStep.Value = 1;
            SetNotice("再次点击红色按钮确认清空。此操作会删除全部历史记录且无法恢复。", KtTone.Warning);
            return;
        }
        _clearStep.Value = 0;
        _ = ClearAsync();
    }

    async Task ClearAsync()
    {
        AppServices.Post(() => _clearBusy.Value = true);
        try
        {
            await AppHost.ChangeHistoryAsync(() => AppServices.Stats.ClearAllAsync());
            AppServices.Post(() => SetNotice("已清空全部记录", KtTone.Success));
        }
        catch (Exception ex)
        {
            AppLog.Error("Clearing statistics failed", ex);
            AppServices.Post(() => SetNotice("清空失败：" + ex.Message, KtTone.Danger));
        }
        finally
        {
            AppServices.Post(() => _clearBusy.Value = false);
        }
        await LoadStorageAsync();
    }

    void OnRefreshStorage()
    {
        _storageLoading.Value = true;
        _ = LoadStorageAsync();
    }

    async Task LoadStateAsync()
    {
        try
        {
            bool autoStart = StartupRegistration.IsEnabled();
            AppServices.Post(() => _autoStart.Value = autoStart);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Reading auto-start state failed: " + ex.Message);
        }
        await LoadStorageAsync();
    }

    async Task LoadStorageAsync()
    {
        try
        {
            StorageInfo info = await AppServices.Stats.GetStorageInfoAsync();
            AppServices.Post(() =>
            {
                _storage.Value = info;
                _storageLoading.Value = false;
            });
        }
        catch (Exception ex)
        {
            AppLog.Warn("Reading storage info failed: " + ex.Message);
            AppServices.Post(() => _storageLoading.Value = false);
        }
    }

    KtTone RecordingBadgeTone => Live.Status switch
    {
        RecordingStatus.Running => KtTone.Success,
        RecordingStatus.Paused => KtTone.Warning,
        RecordingStatus.Error or RecordingStatus.NoPermission => KtTone.Danger,
        _ => KtTone.Neutral,
    };

    string ClearButtonClass => "kt-btn kt-btn-sm " + (_clearStep.Value != 0 ? "kt-btn-danger kt-btn-solid" : "kt-btn-secondary");

    string ClearButtonText()
    {
        if (_clearBusy.Value) return "正在清空…";
        return _clearStep.Value != 0 ? "再次点击确认清空" : "清空全部记录";
    }

    static string SystemText
    {
        get
        {
            string name = OperatingSystem.IsMacOS() ? "macOS" : OperatingSystem.IsWindows() ? "Windows" : "Linux";
            return $"{name} {Environment.OSVersion.Version.ToString(2)}（{RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()}）";
        }
    }

    static string AppVersionText => "v" + AppConstants.Version;

    string StorageSizeText() => _storage.Value is { } info ? FormatBytes(info.DatabaseBytes) : "…";

    string KeyEventsText() => _storage.Value is { } info ? Fmt.Num(info.KeyEvents) : "…";

    string MouseEventsText() => _storage.Value is { } info ? Fmt.Num(info.MouseEvents) : "…";

    string OldestText() => _storage.Value is { OldestLocal: { } oldest } ? Fmt.DateFull(DateOnly.FromDateTime(oldest)) : "—";

    static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return bytes + " B";
        double kb = bytes / 1024.0;
        if (kb < 1024) return kb.ToString("0.#", CultureInfo.InvariantCulture) + " KB";
        double mb = kb / 1024.0;
        if (mb < 1024) return mb.ToString("0.##", CultureInfo.InvariantCulture) + " MB";
        return (mb / 1024.0).ToString("0.##", CultureInfo.InvariantCulture) + " GB";
    }
}
