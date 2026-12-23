using System.Globalization;
using AwA.Arc;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTraceNext.Native;
using KeyTraceNext.Services;

namespace KeyTraceNext;

public sealed record EventFilter(string Id, string Label, long Count);

public sealed record EventRow(int Index, InputEventItem Item);

public partial class HistoryPage
{
    const int PageSize = 50;

    static readonly (KeyCode Code, string Name, string Raw, string Short)[] s_keyLookup = BuildKeyLookup();

    readonly State<string> _filter = new("all");
    readonly State<string> _search = new("");
    readonly State<int> _page = new(0);
    readonly State<DateTime?> _anchor = new((DateTime?)null);
    readonly State<int> _rev = new(0);

    readonly object _gate = new();
    EventQuery? _pendingQuery;
    bool _reloading;
    bool _dirty;
    int _version;
    EventPage? _result;
    bool _busy;
    string? _error;

    public StatsSnapshot? Snapshot { get; set; }

    public bool Loading { get; set; }

    static (KeyCode Code, string Name, string Raw, string Short)[] BuildKeyLookup()
    {
        KeyCode[] codes = Enum.GetValues<KeyCode>();
        (KeyCode Code, string Name, string Raw, string Short)[] lookup = new (KeyCode Code, string Name, string Raw, string Short)[codes.Length];
        for (int i = 0; i < codes.Length; i++)
        {
            KeyCode code = codes[i];
            string raw = code.ToString();
            string name = KeyCatalog.GetKeyName(code);
            string shortRaw = raw.StartsWith("Vc", StringComparison.OrdinalIgnoreCase) ? raw[2..] : raw;
            lookup[i] = (code, name, raw, shortRaw);
        }
        return lookup;
    }

    static List<KeyCode> ResolveKeyCodes(string term)
    {
        List<KeyCode> exact = [];
        List<KeyCode> partial = [];
        foreach ((KeyCode code, string name, string raw, string shortRaw) in s_keyLookup)
        {
            if (string.Equals(name, term, StringComparison.OrdinalIgnoreCase)
                || string.Equals(raw, term, StringComparison.OrdinalIgnoreCase)
                || string.Equals(shortRaw, term, StringComparison.OrdinalIgnoreCase))
            {
                exact.Add(code);
                continue;
            }
            if (name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || raw.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                partial.Add(code);
            }
        }
        return exact.Count > 0 ? exact : partial;
    }

    protected override void OnMount()
    {
        base.OnMount();
        AppServices.Range.Changed += OnRangeChanged;
        AppServices.DataChanged += OnDataChanged;
        AppServices.UiActiveChanged += OnUiActiveChanged;
        RequestReload();
    }

    protected override void OnUnmount()
    {
        AppServices.Range.Changed -= OnRangeChanged;
        AppServices.DataChanged -= OnDataChanged;
        AppServices.UiActiveChanged -= OnUiActiveChanged;
        Interlocked.Increment(ref _version);
        base.OnUnmount();
    }

    void OnRangeChanged() => AppServices.Post(() =>
    {
        _page.Value = 0;
        _anchor.Value = null;
        RequestReload();
    });

    void OnDataChanged() => AppServices.Post(() =>
    {
        if (!AppServices.IsUiActive) return;
        RequestReload();
    });

    void OnUiActiveChanged() => AppServices.Post(() =>
    {
        if (AppServices.IsUiActive) RequestReload();
    });

    EventQuery BuildQuery()
    {
        RangeSelection range = AppServices.Range.Current;
        string filter = _filter.Value;
        EventFilterKind kind = filter switch
        {
            "key" => EventFilterKind.Key,
            "mouse" => EventFilterKind.Mouse,
            "wheel" => EventFilterKind.Wheel,
            _ => EventFilterKind.All,
        };
        string term = _search.Value.Trim();
        IReadOnlyCollection<KeyCode>? keyCodes = term.Length > 0 ? ResolveKeyCodes(term) : null;
        bool searchKeysOnly = term.Length > 0 && kind == EventFilterKind.All;
        return new EventQuery
        {
            StartLocal = range.StartLocal,
            EndLocalExclusive = range.EndLocalExclusive,
            Kind = kind,
            IncludeKeys = true,
            KeyCodes = keyCodes,
            IncludeButtons = !searchKeysOnly,
            IncludeWheel = !searchKeysOnly,
            NotAfterLocal = _anchor.Value,
            PageIndex = _page.Value,
            PageSize = PageSize,
        };
    }

    void RequestReload()
    {
        EventQuery query = BuildQuery();
        lock (_gate)
        {
            _pendingQuery = query;
            _dirty = true;
            if (_reloading) return;
            _reloading = true;
        }
        _ = ReloadLoopAsync();
    }

    async Task ReloadLoopAsync()
    {
        try
        {
            while (true)
            {
                EventQuery query;
                lock (_gate)
                {
                    if (!_dirty || _pendingQuery is null)
                    {
                        _reloading = false;
                        return;
                    }
                    query = _pendingQuery;
                    _dirty = false;
                }
                int version = Interlocked.Increment(ref _version);
                AppServices.Post(() =>
                {
                    if (version != Volatile.Read(ref _version)) return;
                    _busy = true;
                    _rev.Value++;
                });
                try
                {
                    EventPage page = await AppServices.Stats.QueryEventsAsync(query);
                    AppServices.Post(() =>
                    {
                        if (version != Volatile.Read(ref _version)) return;
                        _result = page;
                        _error = null;
                        _busy = false;
                        if (_page.Value != page.PageIndex) _page.Value = page.PageIndex;
                        _rev.Value++;
                    });
                }
                catch (Exception ex)
                {
                    AppLog.Warn("Loading events failed: " + ex.Message);
                    AppServices.Post(() =>
                    {
                        if (version != Volatile.Read(ref _version)) return;
                        _busy = false;
                        _error = "加载输入记录失败：" + ex.Message;
                        _rev.Value++;
                    });
                }
            }
        }
        catch (Exception ex)
        {
            lock (_gate) _reloading = false;
            AppLog.Warn("Event reload loop failed: " + ex.Message);
        }
    }

    void SelectFilter(string id)
    {
        if (_filter.Value == id) return;
        _filter.Value = id;
        _page.Value = 0;
        RequestReload();
    }

    void OnSearchChanged(string text)
    {
        string value = text ?? "";
        if (_search.Value == value) return;
        _search.Value = value;
        _page.Value = 0;
        RequestReload();
    }

    void JumpTo(DateTime time)
    {
        _anchor.Value = time;
        _page.Value = 0;
        RequestReload();
    }

    void ClearAnchor()
    {
        if (_anchor.Value is null) return;
        _anchor.Value = null;
        _page.Value = 0;
        RequestReload();
    }

    void ResetFilters()
    {
        bool changed = false;
        if (_filter.Value != "all") { _filter.Value = "all"; changed = true; }
        if (_search.Value.Length > 0) { _search.Value = ""; changed = true; }
        if (_anchor.Value is not null) { _anchor.Value = null; changed = true; }
        if (_page.Value != 0) { _page.Value = 0; changed = true; }
        if (changed) RequestReload();
    }

    void GoToPage(int delta)
    {
        EventPage page = _result ?? EventPage.Empty();
        int target = Math.Clamp(page.PageIndex + delta, 0, page.PageCount - 1);
        if (target == _page.Value) return;
        _page.Value = target;
        RequestReload();
    }

    EventPage CurrentPage
    {
        get
        {
            _ = _rev.Value;
            return _result ?? EventPage.Empty();
        }
    }

    bool HasResult
    {
        get
        {
            _ = _rev.Value;
            return _result is not null;
        }
    }

    bool IsBusy
    {
        get
        {
            _ = _rev.Value;
            return _busy;
        }
    }

    string? ErrorText
    {
        get
        {
            _ = _rev.Value;
            return _error;
        }
    }

    string SearchText
    {
        get
        {
            _ = _search.Value;
            return _search.Value;
        }
    }

    DateTime? AnchorTime
    {
        get
        {
            _ = _anchor.Value;
            return _anchor.Value;
        }
    }

    bool IsFiltered => _filter.Value != "all" || _search.Value.Trim().Length > 0 || _anchor.Value is not null;

    bool SearchIgnoredForMouse => _search.Value.Trim().Length > 0 && (_filter.Value == "mouse" || _filter.Value == "wheel");

    IReadOnlyList<EventFilter> Filters
    {
        get
        {
            EventPage page = CurrentPage;
            return
            [
                new("all", "全部", page.KeyTotal + page.MouseTotal + page.WheelTotal),
                new("key", "键盘", page.KeyTotal),
                new("mouse", "鼠标", page.MouseTotal),
                new("wheel", "滚轮", page.WheelTotal),
            ];
        }
    }

    string FilterValue => _filter.Value;

    IReadOnlyList<ChipOption> FilterOptions
    {
        get
        {
            EventPage page = CurrentPage;
            return
            [
                new ChipOption("all", $"全部 {Fmt.Compact(page.KeyTotal + page.MouseTotal + page.WheelTotal)}"),
                new ChipOption("key", $"键盘 {Fmt.Compact(page.KeyTotal)}"),
                new ChipOption("mouse", $"鼠标 {Fmt.Compact(page.MouseTotal)}"),
                new ChipOption("wheel", $"滚轮 {Fmt.Compact(page.WheelTotal)}"),
            ];
        }
    }

    IReadOnlyList<EventRow> Rows
    {
        get
        {
            EventPage page = CurrentPage;
            List<EventRow> rows = new(page.Items.Count);
            for (int i = 0; i < page.Items.Count; i++)
                rows.Add(new EventRow(page.FirstIndex + i, page.Items[i]));
            return rows;
        }
    }

    string EmptyTitle => IsFiltered ? "当前筛选条件下没有事件" : "该时间范围内还没有输入事件";

    string EmptyDescription => IsFiltered
        ? "调整筛选条件、清除搜索词或取消时间定位后再试。"
        : "切换时间范围，或保持应用在后台运行以开始记录。";

    string? EmptyActionLabel => IsFiltered ? "重置筛选" : null;

    static SvgDocument KindIcon(InputEventItem item) => item.Kind switch
    {
        InputEventKind.Key => AppIcons.Keyboard,
        InputEventKind.Mouse => AppIcons.PointerClick,
        _ => AppIcons.Mouse,
    };

    static string KindLabel(InputEventItem item) => item.Kind switch
    {
        InputEventKind.Key => "键盘",
        InputEventKind.Mouse => "鼠标",
        _ => "滚轮",
    };

    static string KindTileClass(InputEventItem item) => item.Kind switch
    {
        InputEventKind.Key => "kt-tile kt-tint-violet flex size-8 shrink-0 items-center justify-center rounded-[10px]",
        InputEventKind.Mouse => "kt-tile kt-tint-pink flex size-8 shrink-0 items-center justify-center rounded-[10px]",
        _ => "kt-tile kt-tint-cyan flex size-8 shrink-0 items-center justify-center rounded-[10px]",
    };

    string AnchorLabel()
    {
        if (_anchor.Value is not { } anchor) return "";
        string day = anchor.Date == DateTime.Today
            ? "今天"
            : anchor.Year == DateTime.Today.Year
                ? anchor.ToString("M月d日", CultureInfo.InvariantCulture)
                : anchor.ToString("yyyy年M月d日", CultureInfo.InvariantCulture);
        return $"{day} {anchor.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}";
    }

    string JumpTip(EventRow row)
        => $"点击定位到 {Fmt.ShortDate(DateOnly.FromDateTime(row.Item.LocalTime))} {Fmt.EventTime(row.Item.LocalTime)} 及更早的记录";

    string FootText()
    {
        EventPage page = CurrentPage;
        if (page.Total == 0) return "";
        if (SearchIgnoredForMouse)
            return "关键字搜索仅作用于键盘事件；切换到“全部”或“键盘”可按名称 / 按键码筛选";
        if (AnchorTime is not null)
            return "当前仅显示锚点时间及更早的记录 · 点击任意一行可重新定位时间锚点";
        return "点击任意一行可将该事件时间设为时间锚点，只显示不晚于该时间的历史记录";
    }

    string PageInfoText()
    {
        EventPage page = CurrentPage;
        if (page.Total == 0) return "共 0 条记录";
        return $"第 {Fmt.Num(page.FirstIndex)}–{Fmt.Num(page.LastIndex)} 条 · 共 {Fmt.Num(page.Total)} 条";
    }

    string PageNumText()
    {
        EventPage page = CurrentPage;
        return $"第 {page.PageIndex + 1} / {page.PageCount} 页";
    }
}
