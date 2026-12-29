using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Models;

/// <summary>一条已记录的输入事件。子类型集合封闭，新增类型时所有 switch 都会得到编译期提示。</summary>
public closed record RecordedEvent(DateTime LocalTime);

public sealed record RecordedKey(DateTime LocalTime, KeyCode Key, bool Pressed, int Mods) : RecordedEvent(LocalTime);

public sealed record RecordedButton(DateTime LocalTime, MouseButton Button, bool Pressed, int X, int Y) : RecordedEvent(LocalTime);

/// <param name="Steps">滚动格数，正值表示向上 / 向右。</param>
public sealed record RecordedWheel(DateTime LocalTime, bool Horizontal, int Steps, int X, int Y) : RecordedEvent(LocalTime);

/// <summary>输入事件的统一显示文案（输入记录页、CSV 导出与演示数据共用）。</summary>
public static class RecordedEventText
{
    extension(RecordedEvent item)
    {
        public string KindLabel => item switch
        {
            RecordedKey => "键盘",
            RecordedButton => "鼠标",
            RecordedWheel => "滚轮",
        };

        public string Title => item switch
        {
            RecordedKey key => KeyCatalog.GetKeyName(key.Key),
            RecordedButton button => KeyCatalog.GetButtonTitle(button.Button),
            RecordedWheel wheel => wheel.Horizontal ? "横向滚轮" : "滚轮",
        };

        /// <summary>动作说明，例如“按下 · Ctrl + Shift”“向下滚动 2 格”。</summary>
        public string Action => item switch
        {
            RecordedKey { Pressed: true, Mods: not 0 } key => "按下 · " + Hotkeys.ModifierText(key.Mods),
            RecordedKey key => PressText(key.Pressed),
            RecordedButton button => PressText(button.Pressed),
            RecordedWheel wheel => $"{WheelDirection(wheel)}滚动 {Math.Abs(wheel.Steps)} 格",
        };

        /// <summary>事件发生时的指针坐标；键盘事件没有坐标。</summary>
        public (int X, int Y)? Position => item switch
        {
            RecordedKey => null,
            RecordedButton button => (button.X, button.Y),
            RecordedWheel wheel => (wheel.X, wheel.Y),
        };
    }

    static string PressText(bool pressed) => pressed ? "按下" : "释放";

    static string WheelDirection(RecordedWheel wheel) => (wheel.Horizontal, wheel.Steps >= 0) switch
    {
        (false, true) => "向上",
        (false, false) => "向下",
        (true, true) => "向右",
        (true, false) => "向左",
    };
}
