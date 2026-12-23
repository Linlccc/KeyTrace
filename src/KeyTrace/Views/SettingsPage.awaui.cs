using System.Globalization;
using AwA.Arc;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

public sealed record ThemeCard(string Value, string Label, string Desc);

public partial class SettingsPage
{
    static readonly ChipOption[] s_retentionOptions =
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

    readonly State<int> _prefsRev = new(0);
    readonly State<int> _liveRev = new(0);
    readonly State<bool> _autoStart = new(false);
    readonly State<StorageInfo?> _storage = new((StorageInfo?)null);
    readonly State<bool> _storageLoading = new(true);
    readonly State<int> _clearStep = new(0);
    readonly State<bool> _clearBusy = new(false);
    readonly State<int> _noticeRev = new(0);
    readonly State<int> _hotkeyUiRev = new(0);
    readonly State<string> _excludedInput = new("");
    readonly State<int> _captureCount = new(0);
    readonly State<int> _restoreStep = new(0);
    readonly State<bool> _ioBusy = new(false);
    readonly Ref<Element> _hotkeyRef = new();

    string? _notice;
    string _noticeTone = "info";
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
        base.OnUnmount();
    }

    void OnPrefsChanged() => AppServices.Post(() =>
    {
        _prefsRev.Value++;
        if (!_hotkeyCapturing) _hotkeyCaptureHint = null;
    });

    void OnLiveStatusChanged() => _liveRev.Value++;

    bool SilentStart
    {
        get
        {
            _ = _prefsRev.Value;
            return AppServices.Prefs.SilentStart;
        }
    }

    bool CloseToTray
    {
        get
        {
            _ = _prefsRev.Value;
            return AppServices.Prefs.CloseToTray;
        }
    }

    bool RecordKeyboard
    {
        get
        {
            _ = _prefsRev.Value;
            return AppServices.Prefs.RecordKeyboard;
        }
    }

    bool RecordMouse
    {
        get
        {
            _ = _prefsRev.Value;
            return AppServices.Prefs.RecordMouse;
        }
    }

    int IdleGapMinutes
    {
        get
        {
            _ = _prefsRev.Value;
            return AppServices.Prefs.IdleGapMinutes;
        }
    }

    ThemeMode CurrentTheme
    {
        get
        {
            _ = _prefsRev.Value;
            return AppServices.Prefs.Theme;
        }
    }

    RetentionOption CurrentRetention
    {
        get
        {
            _ = _prefsRev.Value;
            return AppServices.Prefs.Retention;
        }
    }

    bool IsPausedNow
    {
        get
        {
            _ = _liveRev.Value;
            return AppServices.Live.IsPaused;
        }
    }

    bool CanToggleRecording
    {
        get
        {
            _ = _liveRev.Value;
            RecordingStatus status = AppServices.Live.Status;
            return status is RecordingStatus.Running or RecordingStatus.Paused;
        }
    }

    string PauseDesc
    {
        get
        {
            _ = _liveRev.Value;
            return AppServices.Live.Status switch
            {
                RecordingStatus.Paused => "记录已暂停，期间的键鼠操作不会被统计",
                RecordingStatus.Running => "打开后临时暂停全局键鼠监听，再次关闭即可继续记录",
                RecordingStatus.NoPermission => AppServices.Live.StatusMessage ?? "缺少系统权限，无法开始记录",
                RecordingStatus.Error => AppServices.Live.StatusMessage ?? "全局输入监听启动失败",
                _ => "正在初始化全局输入监听",
            };
        }
    }

    string? Notice
    {
        get
        {
            _ = _noticeRev.Value;
            return _notice;
        }
    }

    string NoticeTone
    {
        get
        {
            _ = _noticeRev.Value;
            return _noticeTone;
        }
    }

    void SetNotice(string? text, string tone = "info")
    {
        _notice = text;
        _noticeTone = tone;
        _noticeRev.Value++;
    }

    AlertTone NoticeAlertTone => NoticeTone switch
    {
        "ok" => AlertTone.Success,
        "warn" => AlertTone.Warning,
        "error" => AlertTone.Danger,
        _ => AlertTone.Info,
    };

    void DismissNotice() => SetNotice(null);

    void OnAutoStartChanged(bool value)
    {
        if (AutoStartService.SetEnabled(value))
        {
            _autoStart.Value = value;
            SetNotice(value ? "已开启开机自启动" : "已关闭开机自启动", "ok");
        }
        else
        {
            SetNotice("修改开机自启动失败，请检查系统权限", "error");
        }
    }

    void OnSilentStartChanged(bool value) => AppServices.Prefs.SetSilentStart(value);

    void OnCloseToTrayChanged(bool value) => AppServices.Prefs.SetCloseToTray(value);

    void OnRecordKeyboardChanged(bool value)
    {
        if (AppServices.Prefs.RecordKeyboard == value) return;
        AppServices.Prefs.SetRecordKeyboard(value);
        SetNotice(value ? "已开启键盘记录" : "已关闭键盘记录，键盘事件将不再写入数据库", "info");
    }

    void OnRecordMouseChanged(bool value)
    {
        if (AppServices.Prefs.RecordMouse == value) return;
        AppServices.Prefs.SetRecordMouse(value);
        SetNotice(value ? "已开启鼠标记录" : "已关闭鼠标记录，点击、滚轮与移动距离将不再写入数据库", "info");
    }

    void SelectIdleGap(int minutes)
    {
        if (IdleGapMinutes == minutes) return;
        AppServices.Prefs.SetIdleGapMinutes(minutes);
        SetNotice($"空闲阈值已调整为 {minutes} 分钟", "info");
    }

    IReadOnlyList<ChipOption> IdleOptions
    {
        get
        {
            int current = IdleGapMinutes;
            List<ChipOption> options = [];
            bool added = false;
            foreach (int minutes in s_idlePresets)
            {
                if (!added && current < minutes && current != 0)
                {
                    options.Add(new ChipOption(current.ToString(CultureInfo.InvariantCulture), $"{current} 分钟"));
                    added = true;
                }
                options.Add(new ChipOption(minutes.ToString(CultureInfo.InvariantCulture), $"{minutes} 分钟"));
                if (minutes == current) added = true;
            }
            if (!added) options.Add(new ChipOption(current.ToString(CultureInfo.InvariantCulture), $"{current} 分钟"));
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
            _ = _prefsRev.Value;
            string saved = AppServices.Prefs.Hotkey;
            if (string.IsNullOrWhiteSpace(saved)) return "";
            return Hotkeys.FormatText(saved) ?? saved;
        }
    }

    bool HotkeyDisabled
    {
        get
        {
            _ = _prefsRev.Value;
            return string.IsNullOrWhiteSpace(AppServices.Prefs.Hotkey);
        }
    }

    IReadOnlyList<string> HotkeyParts
    {
        get
        {
            _ = _prefsRev.Value;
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
        if (HotkeyCapturing) return "flex cursor-pointer items-center gap-3 rounded-control border-2 border-accent bg-accent-subtle/40 px-4 py-3 outline-none transition-colors";
        return HotkeyDisabled
            ? "flex cursor-pointer items-center gap-3 rounded-control border border-dashed border-border-strong bg-surface px-4 py-3 outline-none transition-colors hover:border-accent"
            : "flex cursor-pointer items-center gap-3 rounded-control border border-border bg-surface px-4 py-3 outline-none transition-colors hover:border-border-strong focus-visible:ring-2 focus-visible:ring-focus-ring";
    }

    string HotkeyValueClass()
    {
        if (HotkeyCapturing)
        {
            return HotkeyCaptureText().StartsWith("请按下新的", StringComparison.Ordinal)
                ? "text-[15px] font-semibold tracking-wide text-accent-strong"
                : "text-[15px] font-semibold tracking-wide text-danger";
        }
        return HotkeyDisabled ? "text-[15px] font-semibold tracking-wide text-muted" : "text-[15px] font-semibold tracking-wide text-foreground";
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
            CancelHotkeyCapture();
            return;
        }
        BeginHotkeyCapture();
    }

    void BeginHotkeyCapture()
    {
        _hotkeyCapturing = true;
        _hotkeyCaptureHint = null;
        _hotkeyUiRev.Value++;
        AppServices.Post(() => _hotkeyRef.Current?.Focus());
    }

    void CancelHotkeyCapture()
    {
        if (!_hotkeyCapturing) return;
        _hotkeyCapturing = false;
        _hotkeyCaptureHint = null;
        _hotkeyUiRev.Value++;
    }

    void OnHotkeyBlur(FocusEvent e)
    {
        if (_hotkeyCapturing) CancelHotkeyCapture();
    }

    static bool IsModifierOnlyKey(PhysicalKey key) => key is PhysicalKey.ShiftLeft or PhysicalKey.ShiftRight
        or PhysicalKey.ControlLeft or PhysicalKey.ControlRight
        or PhysicalKey.AltLeft or PhysicalKey.AltRight
        or PhysicalKey.MetaLeft or PhysicalKey.MetaRight;

    void OnHotkeyKeyDown(KeyEvent e)
    {
        if (!_hotkeyCapturing || e.IsRepeat) return;
        PhysicalKey key = e.PhysicalKey;
        if (IsModifierOnlyKey(key))
        {
            _hotkeyCaptureHint = "继续按住修饰键，再按下主键（Esc 取消）";
            _hotkeyUiRev.Value++;
            return;
        }
        if (key == PhysicalKey.Escape && e.Modifiers == KeyModifiers.None)
        {
            CancelHotkeyCapture();
            return;
        }
        if (Hotkeys.TryFromKeyEvent(key, e.Modifiers, out GlobalHotKeyGesture gesture))
        {
            _hotkeyCapturing = false;
            _hotkeyCaptureHint = null;
            AppServices.Prefs.SetHotkey(gesture.ToString());
            _hotkeyUiRev.Value++;
            SetNotice($"快捷键已保存为 {Hotkeys.Format(gesture)}", "ok");
            return;
        }
        _hotkeyCaptureHint = e.Modifiers == KeyModifiers.None
            ? $"需要同时按住 Ctrl / {Hotkeys.AltModifierLabel} / Shift / {Hotkeys.MetaModifierLabel} 中的至少一个修饰键"
            : "该按键不支持作为全局快捷键主键，请换一个按键";
        _hotkeyUiRev.Value++;
    }

    void ResetHotkeyToDefault()
    {
        _hotkeyCapturing = false;
        _hotkeyCaptureHint = null;
        _hotkeyUiRev.Value++;
        if (AppServices.Prefs.Hotkey == Hotkeys.DefaultGestureText)
        {
            SetNotice("当前已是默认快捷键 " + (Hotkeys.FormatText(Hotkeys.DefaultGestureText) ?? Hotkeys.DefaultGestureText), "info");
            return;
        }
        AppServices.Prefs.SetHotkey(Hotkeys.DefaultGestureText);
        SetNotice("已恢复默认快捷键 " + (Hotkeys.FormatText(Hotkeys.DefaultGestureText) ?? Hotkeys.DefaultGestureText), "ok");
    }

    void DisableHotkey()
    {
        if (_hotkeyCapturing)
        {
            CancelHotkeyCapture();
            return;
        }
        if (HotkeyDisabled)
        {
            SetNotice("全局快捷键已处于禁用状态", "info");
            return;
        }
        AppServices.Prefs.SetHotkey("");
        SetNotice("全局快捷键已禁用", "info");
    }

    BadgeVariant HotkeyBadgeVariant
    {
        get
        {
            _ = _prefsRev.Value;
            if (HotkeyDisabled) return BadgeVariant.Default;
            if (!AppServices.HotkeySupported) return BadgeVariant.Warning;
            if (AppServices.HotkeyRegistered) return BadgeVariant.Success;
            return AppServices.HotkeyFailure is HotkeyFailureKind.UnsupportedKey or HotkeyFailureKind.Invalid
                ? BadgeVariant.Warning
                : BadgeVariant.Danger;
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

    // ---------- 辅助功能权限（macOS）----------

    bool PermissionMissing
    {
        get
        {
            _ = _liveRev.Value;
            return AppServices.Live.Status == RecordingStatus.NoPermission;
        }
    }

    string PermissionDetail
    {
        get
        {
            _ = _liveRev.Value;
            string detail = AppServices.Live.StatusMessage ?? "";
            return detail.Length > 0 ? detail : PlatformPermission.HookPermissionMessage;
        }
    }

    void OnOpenPermissionSettings()
    {
        PlatformPermission.RequestHookPermission();
        PlatformPermission.OpenHookSettings();
        SetNotice("请在系统设置的“隐私与安全性 → 辅助功能”中允许 KeyTrace，授权后会自动开始记录", "info");
    }

    void OnRecheckPermission()
    {
        if (AppHost.RecheckHookPermission(prompt: false))
            SetNotice("已获得辅助功能权限，开始记录", "ok");
        else
            SetNotice("尚未获得辅助功能权限，请在系统设置中允许 KeyTrace", "warn");
    }

    string HotkeyAboutText() => HotkeyDisabled ? "已禁用" : HotkeyText;

    // ---------- 排除应用 ----------

    IReadOnlyList<string> ExcludedApps
    {
        get
        {
            _ = _prefsRev.Value;
            return AppServices.Prefs.ExcludedApps;
        }
    }

    string ExcludedInput
    {
        get
        {
            _ = _excludedInput.Value;
            return _excludedInput.Value;
        }
    }

    void OnExcludedInputChanged(string text) => _excludedInput.Value = text ?? "";

    void OnExcludedSubmit(SubmitEvent e) => AddExcluded();

    void AddExcluded()
    {
        string raw = _excludedInput.Value.Trim();
        if (raw.Length == 0)
        {
            SetNotice("请输入要排除的进程名，例如 chrome.exe", "warn");
            return;
        }
        string name = AppPreferences.NormalizeAppName(raw);
        if (AppServices.Prefs.AddExcludedApp(name))
        {
            _excludedInput.Value = "";
            SetNotice($"已将 {name} 加入排除列表，切到该应用时自动暂停记录", "ok");
        }
        else
        {
            SetNotice($"{name} 已在排除列表中", "info");
        }
    }

    void RemoveExcluded(string name)
    {
        AppServices.Prefs.RemoveExcludedApp(name);
        SetNotice($"已从排除列表移除 {name}", "info");
    }

    ButtonVariant CaptureButtonVariant => !AppServices.IsDemo && _captureCount.Value > 0 ? ButtonVariant.Primary : ButtonVariant.Secondary;

    string CaptureButtonText()
    {
        _ = _captureCount.Value;
        int count = _captureCount.Value;
        return count > 0 ? $"等待切换… {count} 秒" : "捕获前台应用";
    }

    string ExcludedHint()
    {
        if (!AppServices.ExcludedAppsSupported) return "排除应用当前仅支持 Windows 系统。";
        _ = _captureCount.Value;
        int count = _captureCount.Value;
        if (count > 0) return $"请在 {count} 秒内切换到要排除的应用窗口，倒计时结束后自动读取其进程名并添加；再次点击按钮可取消";
        return "添加后立即生效，无需重启应用；点击“捕获前台应用”后 3 秒会自动读取当前前台窗口的进程名。";
    }

    void OnCaptureForeground()
    {
        if (AppServices.IsDemo)
        {
            SetNotice("演示模式无法读取前台窗口进程名", "warn");
            return;
        }
        if (_captureCount.Value > 0)
        {
            CancelForegroundCapture();
            SetNotice("已取消捕获前台应用", "info");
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
                    SetNotice("无法读取当前前台应用的进程名", "warn");
                    return;
                }
                string normalized = AppPreferences.NormalizeAppName(name);
                if (AppServices.Prefs.AddExcludedApp(normalized))
                    SetNotice($"已捕获并添加 {normalized}，切到该应用时自动暂停记录", "ok");
                else
                    SetNotice($"{normalized} 已在排除列表中", "info");
            });
        }
        catch (Exception ex)
        {
            AppLog.Warn("Capturing foreground app failed: " + ex.Message);
            AppServices.Post(() =>
            {
                if (token != Volatile.Read(ref _captureToken)) return;
                _captureCount.Value = 0;
                SetNotice("捕获前台应用失败", "error");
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
        ? "relative flex cursor-pointer flex-col gap-3 rounded-panel border border-accent bg-surface p-3 shadow-raised ring-2 ring-accent-subtle transition-all"
        : "relative flex cursor-pointer flex-col gap-3 rounded-panel border border-border bg-surface p-3 transition-all hover:border-accent/50 hover:shadow-raised";

    static SvgDocument ThemeIcon(string value) => value switch
    {
        "Light" => AppIcons.Sun,
        "Dark" => AppIcons.Moon,
        _ => AppIcons.Monitor,
    };

    void OnThemeValueChanged(string value)
    {
        if (Enum.TryParse(value, out ThemeMode mode)) SelectTheme(mode);
    }

    IReadOnlyList<ChipOption> RetentionOptions => s_retentionOptions;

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

    bool IoAvailable => !AppServices.IsDemo && AppServices.Storage is not null && AppServices.StorageProvider is not null;

    bool IoBusy
    {
        get
        {
            _ = _ioBusy.Value;
            return _ioBusy.Value;
        }
    }

    string RestoreButtonClass
    {
        get
        {
            _ = _restoreStep.Value;
            return _restoreStep.Value != 0 ? "border-danger bg-danger text-background hover:border-danger hover:bg-danger hover:text-background" : "";
        }
    }

    string RestoreButtonText()
    {
        _ = _restoreStep.Value;
        return _restoreStep.Value != 0 ? "再次点击确认恢复" : "恢复备份…";
    }

    string RangeLabel => AppServices.Range.Current.Label;

    bool TryBeginIo()
    {
        if (!IoAvailable)
        {
            SetNotice("演示模式下不可用导出与备份功能", "warn");
            return false;
        }
        return Interlocked.CompareExchange(ref _ioLock, 1, 0) == 0;
    }

    void EndIo()
    {
        Interlocked.Exchange(ref _ioLock, 0);
        AppServices.Post(() => _ioBusy.Value = false);
    }

    void DisarmRestore()
    {
        if (_restoreStep.Value != 0) _restoreStep.Value = 0;
    }

    static FilePickerFileType MakeFileType(string name, string pattern, string mime)
    {
        FilePickerFileType type = new(name);
        type.Patterns.Add(pattern);
        type.MimeTypes.Add(mime);
        return type;
    }

    static string FileStamp() => DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);

    void ExportSummary(bool json)
    {
        DisarmRestore();
        _ = ExportSummaryAsync(json);
    }

    async Task ExportSummaryAsync(bool json)
    {
        if (!TryBeginIo()) return;
        try
        {
            StorageProvider? provider = AppServices.StorageProvider;
            if (provider is null) return;
            string kind = json ? "JSON" : "CSV";
            string stamp = FileStamp();
            FilePickerOptions options = new()
            {
                Title = json ? "导出完整统计 JSON" : "导出汇总统计 CSV",
                SuggestedFileName = (json ? "KeyTrace-full-" : "KeyTrace-summary-") + stamp + (json ? ".json" : ".csv"),
                DefaultExtension = json ? ".json" : ".csv",
            };
            options.FileTypes.Add(json
                ? MakeFileType("JSON 文件", "*.json", "application/json")
                : MakeFileType("CSV 文件", "*.csv", "text/csv"));
            StorageFile? file = await provider.SaveFileAsync(options);
            if (file is null) return;
            AppServices.Post(() =>
            {
                _ioBusy.Value = true;
                SetNotice($"正在导出{kind}…");
            });
            RangeSelection range = AppServices.Range.Current;
            StatsSnapshot snapshot = await AppServices.Stats.QueryAsync(range, AppServices.Prefs.IdleGapMinutes);
            if (json) await ExportService.ExportJsonAsync(file.Path, snapshot);
            else await ExportService.ExportSummaryCsvAsync(file.Path, snapshot);
            AppServices.Post(() => SetNotice($"已导出{kind}：{file.Name}", "ok"));
        }
        catch (Exception ex)
        {
            AppLog.Error("Exporting summary failed", ex);
            AppServices.Post(() => SetNotice("导出失败：" + ex.Message, "error"));
        }
        finally
        {
            EndIo();
        }
    }

    void ExportEvents()
    {
        DisarmRestore();
        _ = ExportEventsAsync();
    }

    async Task ExportEventsAsync()
    {
        if (!TryBeginIo()) return;
        try
        {
            StorageService? storage = AppServices.Storage;
            StorageProvider? provider = AppServices.StorageProvider;
            if (storage is null || provider is null) return;
            FilePickerOptions options = new()
            {
                Title = "导出原始事件 CSV",
                SuggestedFileName = "KeyTrace-events-" + FileStamp() + ".csv",
                DefaultExtension = ".csv",
            };
            options.FileTypes.Add(MakeFileType("CSV 文件", "*.csv", "text/csv"));
            StorageFile? file = await provider.SaveFileAsync(options);
            if (file is null) return;
            AppServices.Post(() =>
            {
                _ioBusy.Value = true;
                SetNotice("正在导出事件明细…");
            });
            RangeSelection range = AppServices.Range.Current;
            EventQuery query = new()
            {
                StartLocal = range.StartLocal,
                EndLocalExclusive = range.EndLocalExclusive,
                Kind = EventFilterKind.All,
                IncludeKeys = true,
                IncludeButtons = true,
                IncludeWheel = true,
                PageIndex = 0,
                PageSize = 1,
            };
            int rows = await ExportService.ExportEventsCsvAsync(storage, query, file.Path);
            AppServices.Post(() => SetNotice($"已导出 {Fmt.Num(rows)} 条事件：{file.Name}", "ok"));
        }
        catch (Exception ex)
        {
            AppLog.Error("Exporting events failed", ex);
            AppServices.Post(() => SetNotice("导出事件失败：" + ex.Message, "error"));
        }
        finally
        {
            EndIo();
        }
    }

    void Backup() 
    {
        DisarmRestore();
        _ = BackupAsync();
    }

    async Task BackupAsync()
    {
        if (!TryBeginIo()) return;
        try
        {
            StorageService? storage = AppServices.Storage;
            StorageProvider? provider = AppServices.StorageProvider;
            if (storage is null || provider is null) return;
            FilePickerOptions options = new()
            {
                Title = "备份数据库",
                SuggestedFileName = "KeyTrace-backup-" + FileStamp() + ".db",
                DefaultExtension = ".db",
            };
            options.FileTypes.Add(MakeFileType("KeyTrace 数据库备份", "*.db", "application/x-sqlite3"));
            StorageFile? file = await provider.SaveFileAsync(options);
            if (file is null) return;
            AppServices.Post(() =>
            {
                _ioBusy.Value = true;
                SetNotice("正在备份数据库…");
            });
            await storage.BackupToAsync(file.Path);
            AppServices.Post(() => SetNotice($"已备份数据库：{file.Name}", "ok"));
        }
        catch (Exception ex)
        {
            AppLog.Error("Backing up database failed", ex);
            AppServices.Post(() => SetNotice("备份失败：" + ex.Message, "error"));
        }
        finally
        {
            EndIo();
        }
    }

    void OnRestoreClick()
    {
        if (!IoAvailable || Volatile.Read(ref _ioLock) != 0) return;
        if (_restoreStep.Value == 0)
        {
            _restoreStep.Value = 1;
            SetNotice("再次点击“确认恢复”并选择备份文件。恢复会覆盖当前全部数据，且无法撤销。", "warn");
            return;
        }
        _restoreStep.Value = 0;
        _ = RestoreAsync();
    }

    async Task RestoreAsync()
    {
        if (!TryBeginIo()) return;
        try
        {
            StorageService? storage = AppServices.Storage;
            StorageProvider? provider = AppServices.StorageProvider;
            if (storage is null || provider is null) return;
            FilePickerOptions options = new()
            {
                Title = "选择备份文件",
                DefaultExtension = ".db",
            };
            options.FileTypes.Add(MakeFileType("KeyTrace 数据库备份", "*.db", "application/x-sqlite3"));
            StorageFile? file = await provider.OpenFileAsync(options);
            if (file is null) return;
            AppServices.Post(() =>
            {
                _ioBusy.Value = true;
                SetNotice("正在恢复备份…");
            });
            await storage.RestoreFromAsync(file.Path);
            await AppHost.ReseedTodayAsync();
            AppServices.RaiseDataChanged();
            AppServices.Post(() => SetNotice($"已从备份恢复：{file.Name}", "ok"));
        }
        catch (Exception ex)
        {
            AppLog.Error("Restoring backup failed", ex);
            AppServices.Post(() => SetNotice("恢复失败：" + ex.Message, "error"));
        }
        finally
        {
            EndIo();
            await LoadStorageAsync();
        }
    }

    void OnClearClick()
    {
        if (_clearBusy.Value) return;
        DisarmRestore();
        if (_clearStep.Value == 0)
        {
            _clearStep.Value = 1;
            SetNotice("再次点击红色按钮确认清空。此操作会删除全部历史记录且无法恢复。", "warn");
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
            await AppServices.Stats.ClearAllAsync();
            await AppHost.ReseedTodayAsync();
            AppServices.Post(() => SetNotice("已清空全部记录", "ok"));
        }
        catch (Exception ex)
        {
            AppLog.Error("Clearing statistics failed", ex);
            AppServices.Post(() => SetNotice("清空失败：" + ex.Message, "error"));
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
            bool autoStart = AutoStartService.IsEnabled();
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

    BadgeVariant RecordingBadgeVariant
    {
        get
        {
            _ = _liveRev.Value;
            return AppServices.Live.Status switch
            {
                RecordingStatus.Running => BadgeVariant.Success,
                RecordingStatus.Paused => BadgeVariant.Warning,
                RecordingStatus.Error or RecordingStatus.NoPermission => BadgeVariant.Danger,
                _ => BadgeVariant.Default,
            };
        }
    }

    string RecordingBadgeText()
    {
        _ = _liveRev.Value;
        return AppServices.Live.StatusTitle;
    }

    string ClearButtonClass => _clearStep.Value != 0 ? "border-danger bg-danger text-background hover:border-danger hover:bg-danger hover:text-background" : "";

    string RunModeText => AppServices.IsDemo ? "演示数据" : "实时记录";

    string ClearButtonText()
    {
        if (_clearBusy.Value) return "正在清空…";
        return _clearStep.Value != 0 ? "再次点击确认清空" : "清空全部记录";
    }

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
