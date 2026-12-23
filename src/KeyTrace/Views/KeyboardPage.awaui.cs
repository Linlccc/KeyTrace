using System.Globalization;
using AwA.Arc;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

public sealed record NavCell(string Id, KeyCap? Cap);

public sealed record ComboChip(string Text, bool IsMod);

public sealed record RankedCombo(int Rank, ComboCount Item, string Name, string Key, IReadOnlyList<ComboChip> Chips);

public partial class KeyboardPage
{
    const int TopKeyCount = 10;
    const double UnitPx = 40;
    const double KeyGapPx = 4;

    static readonly Dictionary<KeyCode, KeyCap> s_caps = BuildCaps();
    static readonly IReadOnlyList<IReadOnlyList<NavCell>> s_navCells = BuildNavCells();

    static IReadOnlyList<IReadOnlyList<NavCell>> BuildNavCells()
    {
        List<IReadOnlyList<NavCell>> rows = [];
        int r = 0;
        foreach (IReadOnlyList<KeyCap?> row in KeyCatalog.NavRows)
        {
            List<NavCell> cells = [];
            int c = 0;
            foreach (KeyCap? cap in row)
            {
                cells.Add(new NavCell(cap?.Id ?? $"nav-sp-{r}-{c}", cap));
                c++;
            }
            rows.Add(cells);
            r++;
        }
        return rows;
    }

    readonly State<KeyCode?> _selected = new((KeyCode?)null);
    readonly State<int> _pressedRev = new(0);
    readonly HashSet<KeyCode> _pressed = [];

    StatsSnapshot? _cacheSnap;
    Dictionary<KeyCode, long> _counts = [];
    Dictionary<KeyCode, int> _ranks = [];

    public StatsSnapshot? Snapshot { get; set; }

    public bool Loading { get; set; }

    static Dictionary<KeyCode, KeyCap> BuildCaps()
    {
        Dictionary<KeyCode, KeyCap> caps = [];
        foreach (KeyGroup group in KeyCatalog.FunctionRow)
            foreach (KeyCap cap in group.Caps) caps.TryAdd(cap.Key, cap);
        foreach (IReadOnlyList<KeyCap> row in KeyCatalog.MainRows)
            foreach (KeyCap cap in row) caps.TryAdd(cap.Key, cap);
        foreach (IReadOnlyList<KeyCap?> row in KeyCatalog.NavRows)
            foreach (KeyCap? cap in row)
                if (cap is not null) caps.TryAdd(cap.Key, cap);
        foreach (IReadOnlyList<KeyCap> row in KeyCatalog.NumpadMainRows)
            foreach (KeyCap cap in row) caps.TryAdd(cap.Key, cap);
        foreach (KeyCap cap in KeyCatalog.NumpadTallColumn) caps.TryAdd(cap.Key, cap);
        return caps;
    }

    protected override void OnMount()
    {
        base.OnMount();
        AppServices.Live.KeyStateChanged += OnKeyStateChanged;
    }

    protected override void OnUnmount()
    {
        AppServices.Live.KeyStateChanged -= OnKeyStateChanged;
        base.OnUnmount();
    }

    void OnKeyStateChanged(KeyCode key, bool pressed)
    {
        bool changed = pressed ? _pressed.Add(key) : _pressed.Remove(key);
        if (changed) _pressedRev.Value++;
    }

    void SelectKey(KeyCode key) => _selected.Value = key;

    void EnsureCache()
    {
        StatsSnapshot? snap = Snapshot;
        if (ReferenceEquals(snap, _cacheSnap)) return;
        _cacheSnap = snap;
        Dictionary<KeyCode, long> counts = [];
        Dictionary<KeyCode, int> ranks = [];
        if (snap is not null)
        {
            for (int i = 0; i < snap.Keys.Count; i++)
            {
                KeyCount item = snap.Keys[i];
                counts[item.Key] = item.Count;
                ranks[item.Key] = i + 1;
            }
        }
        _counts = counts;
        _ranks = ranks;
    }

    IReadOnlyList<RankedKey> TopKeys
    {
        get
        {
            if (Snapshot is not { Keys.Count: > 0 } snap) return [];
            IReadOnlyList<KeyCount> keys = snap.Keys;
            int count = Math.Min(keys.Count, TopKeyCount);
            RankedKey[] top = new RankedKey[count];
            for (int i = 0; i < count; i++) top[i] = new RankedKey(i + 1, keys[i]);
            return top;
        }
    }

    IReadOnlyList<RankedCombo> Combos
    {
        get
        {
            if (Snapshot is not { Combos.Count: > 0 } snap) return [];
            IReadOnlyList<ComboCount> combos = snap.Combos;
            RankedCombo[] list = new RankedCombo[combos.Count];
            for (int i = 0; i < combos.Count; i++)
            {
                string key = $"{combos[i].Key}-{combos[i].Mods}";
                string keyName = KeyCatalog.GetKeyName(combos[i].Key);
                list[i] = new RankedCombo(i + 1, combos[i], Hotkeys.ComboPrefix(combos[i].Mods) + keyName, key, BuildComboChips(combos[i].Mods, keyName));
            }
            return list;
        }
    }

    static IReadOnlyList<ComboChip> BuildComboChips(int mods, string keyName)
    {
        List<ComboChip> chips = [];
        if ((mods & 1) != 0) chips.Add(new ComboChip("Ctrl", true));
        if ((mods & 2) != 0) chips.Add(new ComboChip(Hotkeys.AltModifierLabel, true));
        if ((mods & 4) != 0) chips.Add(new ComboChip("Shift", true));
        if ((mods & 8) != 0) chips.Add(new ComboChip(Hotkeys.MetaModifierLabel, true));
        chips.Add(new ComboChip(keyName, false));
        return chips;
    }

    static string ComboChipClass(ComboChip chip) => chip.IsMod ? "kt-kbd kt-kbd-mod" : "kt-kbd";

    public static string MetaModifierLabel => Hotkeys.MetaModifierLabel;

    public static string AltModifierLabel => Hotkeys.AltModifierLabel;

    static string ComboShareText(StatsSnapshot snap)
    {
        long total = 0;
        foreach (ComboCount combo in snap.Combos) total += combo.Count;
        return total <= 0 ? "暂无组合键记录" : $"榜单合计 {Fmt.Compact(total)} 次 · 占全部按键 {Fmt.Pct(total, snap.KeyPresses)}";
    }

    KeyCode ActiveKey
    {
        get
        {
            if (_selected.Value is { } key) return key;
            return Snapshot?.TopKey?.Key ?? KeyCode.VcSpace;
        }
    }

    long KeyCountOf(KeyCode key)
    {
        EnsureCache();
        return _counts.TryGetValue(key, out long count) ? count : 0;
    }

    int KeyRankOf(KeyCode key)
    {
        EnsureCache();
        return _ranks.TryGetValue(key, out int rank) ? rank : 0;
    }

    int HeatLevel(KeyCode key)
    {
        long max = Snapshot?.MaxKeyCount ?? 0;
        long count = KeyCountOf(key);
        if (max <= 0 || count <= 0) return 0;
        double ratio = (double)count / max;
        if (ratio < 0.05) return 1;
        if (ratio < 0.12) return 2;
        if (ratio < 0.25) return 3;
        if (ratio < 0.5) return 4;
        return 5;
    }

    string KeyClass(KeyCap cap)
    {
        _ = _pressedRev.Value;
        string cls = "keycap heat-" + HeatLevel(cap.Key).ToString(CultureInfo.InvariantCulture);
        if (_pressed.Contains(cap.Key)) cls += " is-pressed";
        else if (cap.Key == ActiveKey) cls += " is-selected";
        return cls;
    }

    static string KeyStyle(KeyCap cap)
    {
        int w = (int)Math.Round(cap.WidthUnits * UnitPx - KeyGapPx);
        int h = (int)Math.Round(cap.HeightUnits * UnitPx - KeyGapPx);
        return "width:" + w.ToString(CultureInfo.InvariantCulture) + "px;height:" + h.ToString(CultureInfo.InvariantCulture) + "px";
    }

    string KeyTip(KeyCap cap)
    {
        long count = KeyCountOf(cap.Key);
        long total = Snapshot?.KeyPresses ?? 0;
        return count <= 0
            ? KeyCatalog.GetKeyName(cap.Key) + " · 尚未按下"
            : $"{KeyCatalog.GetKeyName(cap.Key)} · {Fmt.Num(count)} 次（{Fmt.Pct(count, total)}）";
    }

    string PressedMetaText()
    {
        _ = _pressedRev.Value;
        return _pressed.Count > 0 ? $"当前按下 {_pressed.Count} 个键" : "实时按键监听中";
    }

    static string KeysValue(StatsSnapshot snap) => Fmt.Num(snap.KeyPresses) + " 次";

    static string UsedValue(StatsSnapshot snap) => snap.UsedKeyCount + " / " + KeyCatalog.LayoutKeys.Count;

    static string TopKeyValue(StatsSnapshot snap) => snap.TopKey is { } top ? KeyCatalog.GetKeyName(top.Key) : "—";

    static string FreqValue(StatsSnapshot snap)
        => snap.ActiveMinutes > 0 ? Fmt.PerMinute(snap.KeyPresses, snap.ActiveMinutes) + " 次/分" : "—";

    long ActiveCount => KeyCountOf(ActiveKey);

    string ActiveLegend
    {
        get
        {
            KeyCode key = ActiveKey;
            return s_caps.TryGetValue(key, out KeyCap? cap) ? cap.Legend : KeyCatalog.GetKeyName(key);
        }
    }

    string ActiveSubtitle(StatsSnapshot snap)
    {
        long count = ActiveCount;
        if (count <= 0) return "所选时间范围内尚未按下过这个按键";
        return $"占全部按键的 {Fmt.Pct(count, snap.KeyPresses)} · 平均每活跃分钟 {Fmt.PerMinute(count, snap.ActiveMinutes)} 次";
    }

    string ActiveBadgeText()
    {
        if (ActiveCount <= 0) return "尚未使用";
        int rank = KeyRankOf(ActiveKey);
        return rank == 1 ? "最常用按键" : rank is >= 2 and <= 3 ? $"高频 Top {rank}" : "已使用";
    }

    BadgeVariant ActiveBadgeVariant
    {
        get
        {
            if (ActiveCount <= 0) return BadgeVariant.Default;
            int rank = KeyRankOf(ActiveKey);
            return rank == 1 ? BadgeVariant.Accent : rank <= 3 ? BadgeVariant.Success : BadgeVariant.Secondary;
        }
    }

    string ActiveRankText()
    {
        int rank = KeyRankOf(ActiveKey);
        return rank > 0 ? $"第 {rank} 名" : "—";
    }
}
