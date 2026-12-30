using System.Globalization;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

public sealed record BattleHit(int Seq, string Text, string Tone, string Style);

/// <summary>战斗场景：每次真实输入都是一次攻击，怪物生命由今日累计输入推算，重启后仍能接上。</summary>
public partial class BattleScene
{
    const double ComboGapSeconds = 1.5;
    const int HitLimit = 6;

    readonly State<int> _rev = new(0);
    readonly List<BattleHit> _hits = [];

    long _damage = GameRules.XpOf(AppServices.Live.Snapshot());
    int _hitSeq;
    int _attackSeq;
    int _combo;
    int _bestCombo;
    DateTime _lastHitAt = DateTime.MinValue;
    int _defeatSeq;
    string? _lastDefeated;
    DateTime _defeatedAt;

    public int Level { get; set; } = 1;

    BattleState Battle { get; set; } = GameRules.BattleOf(GameRules.XpOf(AppServices.Live.Snapshot()));

    MonsterKind Foe => PixelSprites.Monster(Battle);

    string FoeName => (Battle.IsBoss ? "首领 · " : "") + Foe.Name + " Lv." + (Battle.Index + 1).ToString(CultureInfo.InvariantCulture);

    string SceneClass => Battle.IsBoss ? "kt-battle is-boss" : "kt-battle";

    // 两组内容相同的动画交替使用，连续命中时每次都会从头播放
    string HeroMotion => _attackSeq == 0 ? "kt-sprite" : _attackSeq % 2 == 0 ? "kt-sprite is-attack-a" : "kt-sprite is-attack-b";

    string FoeMotion => _attackSeq == 0 ? "kt-sprite" : _attackSeq % 2 == 0 ? "kt-sprite is-hurt-a" : "kt-sprite is-hurt-b";

    string HpClass => Battle.Hp * 4 <= Battle.MaxHp ? "kt-hp-fill is-low" : "kt-hp-fill";

    string ComboBoxClass => _combo switch
    {
        0 => "kt-combo is-off",
        < 20 => "kt-combo",
        < 60 => "kt-combo is-hot",
        _ => "kt-combo is-blazing",
    };

    static string? Hint => AppServices.Live.Status switch
    {
        RecordingStatus.Paused => "记录已暂停，按 P 继续战斗",
        RecordingStatus.NoPermission or RecordingStatus.Error => "尚未开始记录，暂时无法攻击",
        _ => null,
    };

    protected override void OnMount()
    {
        base.OnMount();
        AppServices.Live.KeyStateChanged += OnKey;
        AppServices.Live.MouseButtonChanged += OnButton;
        AppServices.Live.WheelScrolled += OnWheel;
        AppServices.Live.StatusChanged += OnStatusChanged;
        AppServices.Tick += OnTick;
        Sync();
    }

    protected override void OnUnmount()
    {
        AppServices.Live.KeyStateChanged -= OnKey;
        AppServices.Live.MouseButtonChanged -= OnButton;
        AppServices.Live.WheelScrolled -= OnWheel;
        AppServices.Live.StatusChanged -= OnStatusChanged;
        AppServices.Tick -= OnTick;
        base.OnUnmount();
    }

    void OnStatusChanged() => _rev.Value++;

    void OnKey(KeyCode key, bool pressed)
    {
        if (pressed) Strike(1, "key");
    }

    void OnButton(MouseButton button, bool pressed)
    {
        if (pressed) Strike(2, "mouse");
    }

    void OnWheel(int steps) => Strike(Math.Abs(steps), "wheel");

    void Strike(int damage, string tone)
    {
        if (!AppServices.IsUiActive) return;
        DateTime now = DateTime.Now;
        _combo = (now - _lastHitAt).TotalSeconds is >= 0 and <= ComboGapSeconds ? _combo + 1 : 1;
        _bestCombo = Math.Max(_bestCombo, _combo);
        _lastHitAt = now;
        _attackSeq++;
        int seq = ++_hitSeq;
        // 伤害数字在怪物身上错开出现，避免重叠
        string style = $"left:{20 + seq * 37 % 60}%;top:{88 + seq * 23 % 40}px";
        _hits.Add(new BattleHit(seq, "-" + damage.ToString(CultureInfo.InvariantCulture), tone, style));
        if (_hits.Count > HitLimit) _hits.RemoveAt(0);
        Sync();
    }

    void OnTick()
    {
        if (!AppServices.IsUiActive) return;
        DateTime now = DateTime.Now;
        bool changed = false;
        if (_combo > 0 && (now - _lastHitAt).TotalSeconds > ComboGapSeconds)
        {
            _combo = 0;
            _hits.Clear();
            changed = true;
        }
        if (_lastDefeated is not null && (now - _defeatedAt).TotalSeconds > 2)
        {
            _lastDefeated = null;
            changed = true;
        }
        if (changed || GameRules.XpOf(AppServices.Live.Snapshot()) != _damage) Sync();
    }

    void Sync()
    {
        _damage = GameRules.XpOf(AppServices.Live.Snapshot());
        BattleState next = GameRules.BattleOf(_damage);
        if (next.Index > Battle.Index)
        {
            _lastDefeated = Foe.Name;
            _defeatedAt = DateTime.Now;
            _defeatSeq++;
        }
        Battle = next;
        _rev.Value++;
    }
}
