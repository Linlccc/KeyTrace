using System.Globalization;
using AwAUI.Platform;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

public sealed record LiveNavCell(string Id, KeyCap? Cap);

public sealed record LiveHeldChip(string Key, string Text, bool IsMouse, bool IsMore = false);

public sealed record LiveFeedItem(int Seq, string Time, string Text, string Kind);

public partial class LivePage
{
    const double UnitPx = 34;
    const double GapPx = 4;
    const double ComboGapSeconds = 1.5;
    const double ComboResetSeconds = 2.0;
    const int FeedLimit = 5;
    const int HeldChipLimit = 8;
    const int PointerPollMs = 33;
    const double RadarMaxWidth = 560;
    const double RadarMaxHeight = 150;

    static readonly IReadOnlyList<int> s_pips = [0, 1, 2, 3, 4, 5, 6, 7];
    static readonly Dictionary<KeyCode, string> s_legends = BuildLegends();
    static readonly IReadOnlyList<IReadOnlyList<LiveNavCell>> s_navCells = BuildNavCells();

    readonly State<TodayCounters> _counters = new(AppServices.Live.Snapshot());
    readonly State<int> _rev = new(0);
    readonly State<(bool Known, int X, int Y)> _pointer = new((false, 0, 0));
    readonly State<int> _layoutRev = new(0);

    readonly HashSet<KeyCode> _heldKeySet = [];
    readonly List<KeyCode> _heldKeyOrder = [];
    readonly HashSet<MouseButton> _heldButtonSet = [];
    readonly List<MouseButton> _heldButtonOrder = [];
    readonly List<LiveFeedItem> _feed = [];

    int _feedSeq;
    int _combo;
    int _bestCombo;
    DateTime _lastComboAt = DateTime.MinValue;

    bool _mounted;
    Timer? _pointerTimer;
    Screens? _screens;
    ScreenMap.Layout? _cachedMap;
    int _cacheScreensRev = -1;
    bool _cacheKnown;
    int _cacheX;
    int _cacheY;
    bool _hasApplied;
    int _appliedX;
    int _appliedY;

    public StatsSnapshot? Snapshot { get; set; }

    public bool Loading { get; set; }

    static Dictionary<KeyCode, string> BuildLegends()
    {
        Dictionary<KeyCode, string> legends = [];
        void Add(KeyCap cap) => legends.TryAdd(cap.Key, cap.Legend);
        foreach (KeyGroup group in KeyCatalog.FunctionRow)
            foreach (KeyCap cap in group.Caps) Add(cap);
        foreach (IReadOnlyList<KeyCap> row in KeyCatalog.MainRows)
            foreach (KeyCap cap in row) Add(cap);
        foreach (IReadOnlyList<KeyCap?> row in KeyCatalog.NavRows)
            foreach (KeyCap? cap in row)
                if (cap is not null) Add(cap);
        foreach (IReadOnlyList<KeyCap> row in KeyCatalog.NumpadMainRows)
            foreach (KeyCap cap in row) Add(cap);
        foreach (KeyCap cap in KeyCatalog.NumpadTallColumn) Add(cap);
        return legends;
    }

    static IReadOnlyList<IReadOnlyList<LiveNavCell>> BuildNavCells()
    {
        List<IReadOnlyList<LiveNavCell>> rows = [];
        int r = 0;
        foreach (IReadOnlyList<KeyCap?> row in KeyCatalog.NavRows)
        {
            List<LiveNavCell> cells = [];
            int c = 0;
            foreach (KeyCap? cap in row)
            {
                cells.Add(new LiveNavCell(cap?.Id ?? $"live-nav-sp-{r}-{c}", cap));
                c++;
            }
            rows.Add(cells);
            r++;
        }
        return rows;
    }

    protected override void OnMount()
    {
        base.OnMount();
        _mounted = true;
        AppServices.Live.KeyStateChanged += OnKeyStateChanged;
        AppServices.Live.MouseButtonChanged += OnMouseButtonChanged;
        AppServices.Live.WheelScrolled += OnWheelScrolled;
        AppServices.Live.StatusChanged += OnStatusChanged;
        AppServices.Tick += OnTick;
        _screens = AppServices.Screens;
        if (_screens is not null) _screens.Changed += OnScreensChanged;

        foreach (KeyCode key in AppServices.Live.HeldKeys())
            if (_heldKeySet.Add(key)) _heldKeyOrder.Add(key);
        foreach (MouseButton button in AppServices.Live.HeldButtons())
            if (_heldButtonSet.Add(button)) _heldButtonOrder.Add(button);
        _counters.Value = AppServices.Live.Snapshot();

        SyncPointer();
        _pointerTimer = new Timer(_ => AppServices.Post(SyncPointer), null, PointerPollMs, PointerPollMs);
    }

    protected override void OnUnmount()
    {
        _mounted = false;
        _pointerTimer?.Dispose();
        _pointerTimer = null;
        if (_screens is not null) _screens.Changed -= OnScreensChanged;
        _screens = null;
        AppServices.Live.KeyStateChanged -= OnKeyStateChanged;
        AppServices.Live.MouseButtonChanged -= OnMouseButtonChanged;
        AppServices.Live.WheelScrolled -= OnWheelScrolled;
        AppServices.Live.StatusChanged -= OnStatusChanged;
        AppServices.Tick -= OnTick;
        base.OnUnmount();
    }

    void OnScreensChanged() => AppServices.Post(InvalidateLayout);

    void OnStatusChanged()
    {
        AppServices.Post(() =>
        {
            InvalidateLayout();
            _rev.Value++;
        });
    }

    void InvalidateLayout()
    {
        if (!_mounted) return;
        _cacheScreensRev = -1;
        _layoutRev.Value++;
    }

    void SyncPointer()
    {
        if (!_mounted) return;
        bool known = AppServices.Live.TryGetPointer(out int x, out int y);
        if (known == _hasApplied && (!known || (x == _appliedX && y == _appliedY))) return;
        _hasApplied = known;
        _appliedX = x;
        _appliedY = y;
        _pointer.Value = (known, x, y);
    }

    void OnTick()
    {
        _counters.Value = AppServices.Live.Snapshot();
        if (_combo > 0 && (DateTime.Now - _lastComboAt).TotalSeconds > ComboResetSeconds)
        {
            _combo = 0;
            _lastComboAt = DateTime.MinValue;
            _rev.Value++;
        }
    }

    void OnKeyStateChanged(KeyCode key, bool pressed)
    {
        bool changed;
        if (pressed)
        {
            changed = _heldKeySet.Add(key);
            if (changed) _heldKeyOrder.Insert(0, key);
        }
        else
        {
            changed = _heldKeySet.Remove(key);
            if (changed) _heldKeyOrder.Remove(key);
        }
        if (!changed) return;
        if (pressed)
        {
            AddFeed("key", KeyCatalog.GetKeyName(key) + " 按下");
            RegisterCombo();
        }
        else
        {
            _rev.Value++;
        }
    }

    void OnMouseButtonChanged(MouseButton button, bool pressed)
    {
        bool changed;
        if (pressed)
        {
            changed = _heldButtonSet.Add(button);
            if (changed) _heldButtonOrder.Insert(0, button);
        }
        else
        {
            changed = _heldButtonSet.Remove(button);
            if (changed) _heldButtonOrder.Remove(button);
        }
        if (!changed) return;
        if (pressed)
        {
            AddFeed("mouse", KeyCatalog.GetButtonShortName(button) + " 按下");
            RegisterCombo();
        }
        else
        {
            _rev.Value++;
        }
    }

    void OnWheelScrolled(int steps)
    {
        AddFeed("wheel", "滚轮" + KeyCatalog.GetWheelDirectionName(steps));
        _rev.Value++;
    }

    void AddFeed(string kind, string text)
    {
        _feed.Insert(0, new LiveFeedItem(++_feedSeq, Fmt.EventTime(DateTime.Now), text, kind));
        if (_feed.Count > FeedLimit) _feed.RemoveRange(FeedLimit, _feed.Count - FeedLimit);
    }

    void RegisterCombo()
    {
        DateTime now = DateTime.Now;
        _combo = _lastComboAt != DateTime.MinValue && (now - _lastComboAt).TotalSeconds <= ComboGapSeconds ? _combo + 1 : 1;
        if (_combo > _bestCombo) _bestCombo = _combo;
        _lastComboAt = now;
        _rev.Value++;
    }

    // ============ 读数 ============

    string KeysValue => Fmt.Num(_counters.Value.Keys);

    string ClicksValue => Fmt.Num(_counters.Value.Clicks);

    string WheelValue => Fmt.Num(_counters.Value.WheelSteps);

    string DistanceValue => Fmt.Distance(_counters.Value.DistancePx).Value;

    string DistanceUnit => Fmt.Distance(_counters.Value.DistancePx).Unit;

    // ============ 实时状态 ============

    RecordingStatus LiveStatus
    {
        get
        {
            _ = _rev.Value;
            return AppServices.Live.Status;
        }
    }

    string LiveBadgeText => LiveStatus switch
    {
        RecordingStatus.Running => "LIVE",
        RecordingStatus.Paused => "PAUSE",
        RecordingStatus.NoPermission => "NO AUTH",
        RecordingStatus.Error => "ERROR",
        _ => "BOOT",
    };

    string LiveBadgeClass() => LiveStatus switch
    {
        RecordingStatus.Running => "kt-live-badge",
        RecordingStatus.Paused => "kt-live-badge kt-live-badge-warn",
        RecordingStatus.NoPermission or RecordingStatus.Error => "kt-live-badge kt-live-badge-danger",
        _ => "kt-live-badge kt-live-badge-idle",
    };

    string LiveStatusTitle
    {
        get
        {
            _ = _rev.Value;
            return AppServices.Live.StatusTitle;
        }
    }

    string LiveStatusDotClass() => LiveStatus switch
    {
        RecordingStatus.Running => "kt-status-dot kt-dot-ok",
        RecordingStatus.Paused => "kt-status-dot kt-dot-warn",
        RecordingStatus.NoPermission or RecordingStatus.Error => "kt-status-dot kt-dot-danger",
        _ => "kt-status-dot kt-dot-idle",
    };

    // ============ 键盘 ============

    string KeyClass(KeyCap cap)
    {
        _ = _rev.Value;
        return _heldKeySet.Contains(cap.Key) ? "kt-live-key is-down" : "kt-live-key";
    }

    string KeyTip(KeyCap cap)
    {
        _ = _rev.Value;
        return _heldKeySet.Contains(cap.Key) ? cap.Legend + " · 按下中" : cap.Legend;
    }

    static string KeyStyle(KeyCap cap)
    {
        double extra = cap.Id is "prtsc" or "scrlk" or "pause" or "npenter" ? 8 : 0;
        string w = (cap.WidthUnits * UnitPx - GapPx + extra).ToString("0.##", CultureInfo.InvariantCulture) + "px";
        string h = (cap.HeightUnits * UnitPx - GapPx).ToString("0.##", CultureInfo.InvariantCulture) + "px";
        return "width:" + w + ";height:" + h;
    }

    static string NavSpacerStyle => "width:" + (UnitPx - GapPx).ToString("0.##", CultureInfo.InvariantCulture) + "px;height:" + (UnitPx - GapPx).ToString("0.##", CultureInfo.InvariantCulture) + "px";

    // ============ 鼠标 ============

    string MousePartClass(MouseButton button, string baseClass)
    {
        _ = _rev.Value;
        return _heldButtonSet.Contains(button) ? baseClass + " is-down" : baseClass;
    }

    string MouseDownCount
    {
        get
        {
            _ = _rev.Value;
            return _heldButtonOrder.Count.ToString(CultureInfo.InvariantCulture);
        }
    }

    // ============ 连击 ============

    string ComboValueText
    {
        get
        {
            _ = _rev.Value;
            return "×" + _combo.ToString(CultureInfo.InvariantCulture);
        }
    }

    string ComboClass
    {
        get
        {
            _ = _rev.Value;
            return _combo > 0 ? "kt-live-combo-value is-hot" : "kt-live-combo-value";
        }
    }

    string BestComboText
    {
        get
        {
            _ = _rev.Value;
            return "最佳 ×" + _bestCombo.ToString(CultureInfo.InvariantCulture);
        }
    }

    string ComboHint
    {
        get
        {
            _ = _rev.Value;
            return _combo > 0 ? "连击中 · 停手 2 秒清零" : "1.5 秒内连续输入累计";
        }
    }

    IReadOnlyList<int> ComboPips => s_pips;

    string ComboPipClass(int index)
    {
        _ = _rev.Value;
        return index < Math.Min(_combo, s_pips.Count) ? "kt-live-pip is-on" : "kt-live-pip";
    }

    // ============ 当前按住 ============

    int HeldKeyCount
    {
        get
        {
            _ = _rev.Value;
            return _heldKeyOrder.Count;
        }
    }

    int HeldButtonCount
    {
        get
        {
            _ = _rev.Value;
            return _heldButtonOrder.Count;
        }
    }

    string HeldTagText
    {
        get
        {
            _ = _rev.Value;
            int total = _heldKeyOrder.Count + _heldButtonOrder.Count;
            return total > 0 ? "HELD " + total.ToString(CultureInfo.InvariantCulture) : "HELD";
        }
    }

    IReadOnlyList<LiveHeldChip> HeldChips
    {
        get
        {
            _ = _rev.Value;
            List<LiveHeldChip> chips = [];
            int total = _heldKeyOrder.Count + _heldButtonOrder.Count;
            foreach (KeyCode key in _heldKeyOrder)
            {
                if (chips.Count >= HeldChipLimit) break;
                chips.Add(new LiveHeldChip("k" + (int)key, KeyCatalog.GetKeyName(key), false));
            }
            foreach (MouseButton button in _heldButtonOrder)
            {
                if (chips.Count >= HeldChipLimit) break;
                chips.Add(new LiveHeldChip("m" + (int)button, KeyCatalog.GetButtonShortName(button), true));
            }
            if (total > HeldChipLimit)
                chips.Add(new LiveHeldChip("more", "+" + (total - HeldChipLimit).ToString(CultureInfo.InvariantCulture), false, true));
            return chips;
        }
    }

    static string HeldChipClass(LiveHeldChip chip)
        => chip.IsMore ? "kt-live-chip kt-live-chip-more" : chip.IsMouse ? "kt-live-chip kt-live-chip-mouse" : "kt-live-chip kt-live-chip-key";

    string HeldFootText
    {
        get
        {
            _ = _rev.Value;
            int keys = _heldKeyOrder.Count;
            int buttons = _heldButtonOrder.Count;
            if (keys + buttons == 0) return "等待按下键盘或鼠标";
            return keys.ToString(CultureInfo.InvariantCulture) + " 个按键 · " + buttons.ToString(CultureInfo.InvariantCulture) + " 个鼠标键";
        }
    }

    // ============ 最近输入 ============

    IReadOnlyList<LiveFeedItem> FeedItems
    {
        get
        {
            _ = _rev.Value;
            return _feed;
        }
    }

    static string FeedDotClass(LiveFeedItem item) => item.Kind switch
    {
        "key" => "kt-live-log-dot kt-live-dot-key",
        "mouse" => "kt-live-log-dot kt-live-dot-mouse",
        _ => "kt-live-log-dot kt-live-dot-wheel",
    };

    // ============ 指针与屏幕 ============

    ScreenMap.Layout? Map
    {
        get
        {
            (bool known, int x, int y) = _pointer.Value;
            int rev = _layoutRev.Value;
            if (_cachedMap is null || rev != _cacheScreensRev || known != _cacheKnown || x != _cacheX || y != _cacheY)
            {
                _cachedMap = ScreenMap.Build(CurrentScreens(), rawIsPhysical: !OperatingSystem.IsMacOS(), known, x, y, RadarMaxWidth, RadarMaxHeight);
                _cacheScreensRev = rev;
                _cacheKnown = known;
                _cacheX = x;
                _cacheY = y;
            }
            return _cachedMap;
        }
    }

    static IReadOnlyList<Screen>? CurrentScreens()
    {
        try
        {
            return AppServices.Screens?.All;
        }
        catch
        {
            return null;
        }
    }

    string PointerXText => Map is { OnScreen: true } map ? Fmt.Num((long)Math.Round(map.GlobalX)) : "—";

    string PointerYText => Map is { OnScreen: true } map ? Fmt.Num((long)Math.Round(map.GlobalY)) : "—";

    string PointerScreenText
    {
        get
        {
            if (Map is { OnScreen: true, Active: { } cell }) return cell.Label + (cell.IsPrimary ? " · 主屏" : "");
            return "—";
        }
    }

    string PointerRegionText => Map is { OnScreen: true } map ? map.Region : "—";

    string PointerRatioText => Map is { OnScreen: true } map ? Percent(map.RatioX) + " · " + Percent(map.RatioY) : "—";

    string PointerSpecText => Map is { OnScreen: true, Active: { } cell } ? cell.Resolution : "—";

    string PointerNote
    {
        get
        {
            if (Map is not { } map) return "无法获取本机显示器信息";
            if (map.OnScreen) return "共 " + map.Cells.Count.ToString(CultureInfo.InvariantCulture) + " 块显示器 · 逻辑像素";
            return map.HasPointer ? "指针不在显示器范围内" : IdleHint;
        }
    }

    string IdleHint => LiveStatus switch
    {
        RecordingStatus.NoPermission => "缺少系统权限，无法读取指针位置",
        RecordingStatus.Error => "全局输入监听异常，无法读取指针位置",
        RecordingStatus.Starting => "正在启动全局输入监听，稍后显示",
        _ => "移动鼠标后显示指针位置",
    };

    string RadarInfoText
    {
        get
        {
            if (Map is not { } map) return "不可用";
            if (map.OnScreen && map.Active is { } active) return active.Label;
            return map.HasPointer ? "屏外" : "待机";
        }
    }

    string RadarCoordText
    {
        get
        {
            if (Map is not { } map) return "无法获取显示器信息";
            if (!map.OnScreen) return map.HasPointer ? "指针不在屏幕范围内" : "等待指针位置";
            return "全局 " + Fmt.Num((long)Math.Round(map.GlobalX)) + " × " + Fmt.Num((long)Math.Round(map.GlobalY));
        }
    }

    string RadarMetaText
    {
        get
        {
            if (Map is not { } map) return "";
            if (map.OnScreen && map.Active is { } active) return active.Label + " · " + map.Region;
            return map.Cells.Count.ToString(CultureInfo.InvariantCulture) + " 块显示器";
        }
    }

    static string Px(double value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "px";

    static string Percent(double ratio) => ((int)Math.Round(ratio * 100)).ToString(CultureInfo.InvariantCulture) + "%";

    static string CanvasStyle(ScreenMap.Layout map) => "width:" + Px(map.CanvasWidth) + ";height:" + Px(map.CanvasHeight);

    static string CellStyle(ScreenMap.Cell cell) => "left:" + Px(cell.X) + ";top:" + Px(cell.Y) + ";width:" + Px(cell.Width) + ";height:" + Px(cell.Height);

    static string CellClass(ScreenMap.Layout map, ScreenMap.Cell cell) => cell == map.Active ? "kt-live-screen is-active" : "kt-live-screen";

    static string CrossHStyle(ScreenMap.Cell cell, ScreenMap.Layout map) => "left:" + Px(cell.X) + ";top:" + Px(map.PointerY) + ";width:" + Px(cell.Width);

    static string CrossVStyle(ScreenMap.Cell cell, ScreenMap.Layout map) => "left:" + Px(map.PointerX) + ";top:" + Px(cell.Y) + ";height:" + Px(cell.Height);

    static string PointerStyle(ScreenMap.Layout map) => "left:" + Px(map.PointerX) + ";top:" + Px(map.PointerY);

    // ============ 今日主力 ============

    string TopKeyLegend(KeyCode key) => s_legends.TryGetValue(key, out string? legend) ? legend : KeyCatalog.GetKeyName(key);

    string TopButtonText
    {
        get
        {
            if (Snapshot is not { Buttons.Count: > 0 } snap) return "—";
            ButtonCount best = snap.Buttons[0];
            foreach (ButtonCount item in snap.Buttons)
                if (item.Count > best.Count) best = item;
            return KeyCatalog.GetButtonShortName(best.Button) + " · " + Fmt.Num(best.Count) + " 次";
        }
    }

    string ActiveTimeText => Snapshot is { } snap ? Fmt.Duration(snap.ActiveMinutes) : "—";

    string ApmText => Snapshot is { } snap ? Fmt.PerMinute(snap.KeyPresses + snap.MouseClicks, snap.ActiveMinutes) + " 次/分" : "—";

    string PeakHourText => Snapshot is { PeakHour: { } peak } ? Fmt.HourRange(peak.Hour) : "—";

    string StreakText => Snapshot is { } snap ? snap.StreakDays.ToString(CultureInfo.InvariantCulture) + " 天" : "—";

    string LoadoutFoot => Snapshot is { } snap ? "今日共 " + Fmt.Compact(snap.KeyPresses + snap.MouseClicks) + " 次输入" : "暂无统计数据";
}
