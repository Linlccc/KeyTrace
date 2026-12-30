using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;
using KeyTrace.Views.Components;
using UIText = AwAUI.UI.Text;

namespace KeyTrace.Views;

public sealed record ComboChip(string Text, bool IsMod);

public sealed record RankedCombo(int Rank, ComboCount Item, string Name, string Key, IReadOnlyList<ComboChip> Chips);

public partial class KeyboardPage
{
    const int TopKeyCount = 10;
    const double UnitPx = 40;
    const double SectionGapPx = 16;

    readonly State<KeyCode?> _selected = new((KeyCode?)null);
    readonly State<int> _pressedRev = new(0);
    readonly HashSet<KeyCode> _pressed = [];

    StatsSnapshot? _cacheSnap;
    Dictionary<KeyCode, long> _counts = [];
    Dictionary<KeyCode, int> _ranks = [];

    public StatsSnapshot? Snapshot { get; set; }

    public bool Loading { get; set; }

    /// <summary>打开页面时预先选中的按键。</summary>
    public KeyCode? InitialKey { get; set; }

    protected override void OnMount()
    {
        base.OnMount();
        _selected.Value = InitialKey;
        _pressed.UnionWith(AppServices.Live.HeldKeys());
        _pressedRev.Value++;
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
                list[i] = new RankedCombo(i + 1, combos[i], KeyCatalog.GetComboName(combos[i]), key, BuildComboChips(combos[i].Mods, keyName));
            }
            return list;
        }
    }

    static IReadOnlyList<ComboChip> BuildComboChips(int mods, string keyName)
    {
        List<ComboChip> chips = [];
        if ((mods & KeyMods.Ctrl) != 0) chips.Add(new ComboChip("Ctrl", true));
        if ((mods & KeyMods.Alt) != 0) chips.Add(new ComboChip(Hotkeys.AltModifierLabel, true));
        if ((mods & KeyMods.Shift) != 0) chips.Add(new ComboChip("Shift", true));
        if ((mods & KeyMods.Meta) != 0) chips.Add(new ComboChip(Hotkeys.MetaModifierLabel, true));
        chips.Add(new ComboChip(keyName, false));
        return chips;
    }

    static string ComboChipClass(ComboChip chip) => chip.IsMod ? "kt-kbd kt-kbd-mod" : "kt-kbd";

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

    ElementNode RenderCap(KeyCap cap)
    {
        _ = _pressedRev.Value;
        long count = KeyCountOf(cap.Key);
        string cls = "keycap heat-" + ViewText.Num(ViewText.HeatLevel(count, Snapshot?.MaxKeyCount ?? 0));
        if (_pressed.Contains(cap.Key)) cls += " is-pressed";
        else if (cap.Key == ActiveKey) cls += " is-selected";
        Button button = new()
        {
            Class = cls,
            Children = [new UIText(cap.Legend) { Class = "keycap-legend" }, count > 0 ? new UIText(Fmt.Compact(count)) { Class = "keycap-count" } : null],
            OnClick = _ => SelectKey(cap.Key),
        };
        button.Attributes["title"] = KeyTip(cap);
        return button;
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

    static string UsedValue(StatsSnapshot snap) => snap.UsedKeyCount + " / " + KeyCatalog.LayoutKeyCount;

    static string TopKeyValue(StatsSnapshot snap) => snap.TopKey is { } top ? KeyCatalog.GetKeyName(top.Key) : "—";

    static string FreqValue(StatsSnapshot snap)
        => snap.ActiveMinutes > 0 ? Fmt.PerMinute(snap.KeyPresses, snap.ActiveMinutes) + " 次/分" : "—";

    long ActiveCount => KeyCountOf(ActiveKey);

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

    KtTone ActiveBadgeTone
    {
        get
        {
            if (ActiveCount <= 0) return KtTone.Neutral;
            int rank = KeyRankOf(ActiveKey);
            return rank == 1 ? KtTone.Accent : rank <= 3 ? KtTone.Success : KtTone.Neutral;
        }
    }

    string ActiveRankText()
    {
        int rank = KeyRankOf(ActiveKey);
        return rank > 0 ? $"第 {rank} 名" : "—";
    }
}
