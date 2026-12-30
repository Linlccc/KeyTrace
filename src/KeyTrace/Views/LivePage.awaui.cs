using System.Globalization;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;
using UIText = AwAUI.UI.Text;

namespace KeyTrace.Views;

public sealed record LiveHeldChip(string Key, string Text, bool IsMouse, bool IsMore = false);

public sealed record LiveFeedItem(int Seq, string Time, string Text, string Kind);

public partial class LivePage
{
    const double UnitPx = 34;
    const double SectionGapPx = 12;
    const int FeedLimit = 6;
    const int HeldChipLimit = 8;
    const double RadarMaxWidth = 380;
    const double RadarMaxHeight = 150;

    readonly State<int> _rev = new(0);
    readonly PointerTracker _tracker = new(RadarMaxWidth, RadarMaxHeight);

    readonly List<KeyCode> _heldKeyOrder = [];
    readonly List<MouseButton> _heldButtonOrder = [];
    readonly List<LiveFeedItem> _feed = [];

    int _feedSeq;
    int _feedWheelSteps;
    DateTime _lastWheelAt = DateTime.MinValue;

    public StatsSnapshot? Snapshot { get; set; }

    public PlayerState? Player { get; set; }

    public Action? OnOpenHero { get; set; }

    protected override void OnMount()
    {
        base.OnMount();
        AppServices.Live.KeyStateChanged += OnKeyStateChanged;
        AppServices.Live.MouseButtonChanged += OnMouseButtonChanged;
        AppServices.Live.WheelScrolled += OnWheelScrolled;
        AppServices.Live.StatusChanged += OnStatusChanged;

        _heldKeyOrder.AddRange(AppServices.Live.HeldKeys());
        _heldButtonOrder.AddRange(AppServices.Live.HeldButtons());

        _tracker.Start();
        _rev.Value++;
    }

    protected override void OnUnmount()
    {
        _tracker.Dispose();
        AppServices.Live.KeyStateChanged -= OnKeyStateChanged;
        AppServices.Live.MouseButtonChanged -= OnMouseButtonChanged;
        AppServices.Live.WheelScrolled -= OnWheelScrolled;
        AppServices.Live.StatusChanged -= OnStatusChanged;
        base.OnUnmount();
    }

    void OnStatusChanged() => _rev.Value++;

    void OnKeyStateChanged(KeyCode key, bool pressed)
        => OnHeldChanged(_heldKeyOrder, key, pressed, "key", KeyCatalog.GetKeyName);

    void OnMouseButtonChanged(MouseButton button, bool pressed)
        => OnHeldChanged(_heldButtonOrder, button, pressed, "mouse", KeyCatalog.GetButtonShortName);

    /// <summary>更新按住列表（最近按下的排在最前）；按键自动重复不会重复计入。</summary>
    void OnHeldChanged<T>(List<T> held, T item, bool pressed, string kind, Func<T, string> name)
    {
        if (pressed)
        {
            if (held.Contains(item)) return;
            held.Insert(0, item);
            AddFeed(kind, name(item) + " 按下");
            _rev.Value++;
        }
        else if (held.Remove(item))
        {
            _rev.Value++;
        }
    }

    void OnWheelScrolled(int steps)
    {
        // 连续同方向的滚动只占一行，累加格数
        DateTime now = DateTime.Now;
        bool merge = _feed is [{ Kind: "wheel" }, ..]
            && Math.Sign(steps) == Math.Sign(_feedWheelSteps)
            && (now - _lastWheelAt).TotalMilliseconds is >= 0 and <= WheelBurst.GapMs;
        _feedWheelSteps = merge ? _feedWheelSteps + steps : steps;
        _lastWheelAt = now;
        string text = $"滚轮{(steps > 0 ? "向上" : "向下")} {Fmt.Num(Math.Abs(_feedWheelSteps))} 格";
        if (merge) _feed[0] = _feed[0] with { Text = text };
        else AddFeed("wheel", text);
        _rev.Value++;
    }

    void AddFeed(string kind, string text)
    {
        _feed.Insert(0, new LiveFeedItem(++_feedSeq, Fmt.EventTime(DateTime.Now), text, kind));
        if (_feed.Count > FeedLimit) _feed.RemoveRange(FeedLimit, _feed.Count - FeedLimit);
    }

    // ============ 键盘 ============

    ElementNode RenderCap(KeyCap cap)
    {
        bool down = _heldKeyOrder.Contains(cap.Key);
        Div node = new()
        {
            Class = down ? "kt-live-key is-down" : "kt-live-key",
            Children = [new UIText(cap.Legend) { Class = "keycap-legend" }],
        };
        node.Attributes["title"] = KeyCatalog.GetKeyName(cap.Key) + (down ? " · 按下中" : "");
        return node;
    }

    // ============ 鼠标 ============

    string MousePartClass(MouseButton button, string baseClass)
    {
        return _heldButtonOrder.Contains(button) ? baseClass + " is-down" : baseClass;
    }

    // ============ 当前按住 ============

    int HeldCount => _heldKeyOrder.Count + _heldButtonOrder.Count;

    string HeldTagText
    {
        get
        {
            int total = _heldKeyOrder.Count + _heldButtonOrder.Count;
            return total > 0 ? "共 " + total.ToString(CultureInfo.InvariantCulture) + " 个" : "无";
        }
    }

    IReadOnlyList<LiveHeldChip> HeldChips
    {
        get
        {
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

    // ============ 最近输入 ============

    IReadOnlyList<LiveFeedItem> FeedItems => _feed;

    static string FeedDotClass(LiveFeedItem item) => item.Kind switch
    {
        "key" => "kt-live-log-dot kt-live-dot-key",
        "mouse" => "kt-live-log-dot kt-live-dot-mouse",
        _ => "kt-live-log-dot kt-live-dot-wheel",
    };

    // ============ 指针与屏幕 ============

    ScreenMap.Layout? Map => _tracker.Map;

    string PointerRegionText => Map is { OnScreen: true } map ? map.Region : "—";

    string PointerRatioText => Map is { OnScreen: true } map ? Percent(map.RatioX) + " · " + Percent(map.RatioY) : "—";

    string PointerScreenText => Map is { OnScreen: true, Active: { } cell } ? cell.Label + (cell.IsPrimary ? " · 主屏" : "") : "—";

    string PointerSpecText => Map is { OnScreen: true, Active: { } cell } ? cell.Resolution : "—";

    string PointerNote => Map is { OnScreen: false, HasPointer: false } ? PointerTracker.IdleHint : "";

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
            return "全局 " + Fmt.Num((long)Math.Round(map.GlobalX)) + " · " + Fmt.Num((long)Math.Round(map.GlobalY));
        }
    }

    static string Percent(double ratio) => ((int)Math.Round(ratio * 100)).ToString(CultureInfo.InvariantCulture) + "%";

    // ============ 今日主力 ============

    KeyCount? TopKey => Snapshot?.TopKey;

    string TopButtonText
    {
        get
        {
            if (Snapshot is not { Buttons.Count: > 0 } snap) return "—";
            ButtonCount best = snap.Buttons.MaxBy(item => item.Count)!;
            return KeyCatalog.GetButtonShortName(best.Button) + " · " + Fmt.Num(best.Count) + " 次";
        }
    }

    string ActiveTimeText => Snapshot is { } snap ? Fmt.Duration(snap.ActiveMinutes) : "—";

    string ApmText => Snapshot is { } snap ? Fmt.PerMinute(snap.KeyPresses + snap.MouseClicks, snap.ActiveMinutes) + " 次/分" : "—";

    string PeakHourText => Snapshot is { PeakHour: { } peak } ? Fmt.HourRange(peak.Hour) : "—";
}
