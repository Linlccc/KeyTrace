using AwAUI.UI;

namespace KeyTrace.Views.Components;

/// <summary>像素方块开关：2px 墨框轨道 + 12px 方块滑钮，瞬时切换无补间。</summary>
public sealed class KtSwitch : Component
{
    public bool Checked { get; set; }

    public Action<bool>? CheckedChanged { get; set; }

    public bool Disabled { get; set; }

    protected override Node Build()
    {
        string cls = "kt-switch" + (Checked ? " is-on" : "") + (Disabled ? " is-disabled" : "");
        var track = new Div { Class = cls, TabIndex = Disabled ? null : 0 };
        if (!Disabled) track.OnClick = _ => CheckedChanged?.Invoke(!Checked);
        track.Children.Add(new Div { Class = "kt-switch-knob" });
        return track;
    }

    protected override bool PropsEqual(Component other)
        => other is KtSwitch o
            && Checked == o.Checked
            && Disabled == o.Disabled
            && Equals(CheckedChanged, o.CheckedChanged);

    protected override void AdoptProps(Component other)
    {
        var o = (KtSwitch)other;
        Checked = o.Checked;
        Disabled = o.Disabled;
        CheckedChanged = o.CheckedChanged;
    }
}
