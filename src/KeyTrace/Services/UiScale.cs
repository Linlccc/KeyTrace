using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;

namespace KeyTrace.Services;

/// <summary>界面缩放：整体放大或缩小窗口内容；窗口最小尺寸随之变化，超出屏幕的档位不提供。</summary>
public static class UiScale
{
    public const int Default = 100;

    /// <summary>主窗口在 100% 下的最小与初始尺寸。</summary>
    public const float MinWidth = 1180;
    public const float MinHeight = 720;
    const float InitialWidth = 1280;
    const float InitialHeight = 830;

    /// <summary>可选档位（百分比，升序）。</summary>
    public static readonly IReadOnlyList<int> Steps = [75, 90, 100, 110, 125, 150, 175, 200];

    /// <summary>工作区放得下完整界面的档位；100% 及以下始终可用。</summary>
    public static IReadOnlyList<int> Available(Rect? workArea) => [.. Steps.Where(step => step <= Default || Fits(step, workArea))];

    /// <summary>实际生效的档位：偏好在当前屏幕放不下时，取放得下的最大档位。</summary>
    public static int Effective(int preferred, Rect? workArea) => Available(workArea).LastOrDefault(step => step <= preferred, Steps[0]);

    /// <summary>放大（+1）或缩小（-1）一档；0 恢复默认。</summary>
    public static int Step(int current, int direction, Rect? workArea)
    {
        if (direction == 0) return Default;
        IReadOnlyList<int> steps = Available(workArea);
        return direction > 0
            ? steps.FirstOrDefault(step => step > current, steps[^1])
            : steps.LastOrDefault(step => step < current, steps[0]);
    }

    /// <summary>把不在档位中的值（例如手工改过的配置）归到最接近的档位。</summary>
    public static int Normalize(int percent) => Steps.MinBy(step => Math.Abs((long)step - percent));

    public static Rect? WorkAreaOf(Window? window) => (window?.CurrentScreen ?? AppServices.Screens?.Primary)?.WorkingArea;

    /// <summary>主窗口初始尺寸，不超过主屏工作区。</summary>
    public static Size InitialSize(int preferred, Rect? workArea)
    {
        float factor = Effective(preferred, workArea) / 100f;
        float width = InitialWidth * factor;
        float height = InitialHeight * factor;
        if (workArea is { } work)
        {
            width = Math.Max(MinWidth * factor, Math.Min(width, work.Width));
            height = Math.Max(MinHeight * factor, Math.Min(height, work.Height));
        }
        return new Size(width, height);
    }

    /// <summary>把当前偏好应用到主窗口，并保证窗口放得下完整界面。</summary>
    public static void ApplyToMainWindow(Window? window)
    {
        if (window?.Host is not { } host) return;
        Rect? workArea = WorkAreaOf(window);
        float factor = Effective(AppServices.Prefs.UiScale, workArea) / 100f;
        host.ContentScale = factor;
        float minWidth = MinWidth * factor;
        float minHeight = MinHeight * factor;
        window.MinWidth = minWidth;
        window.MinHeight = minHeight;

        Size size = window.ClientSize;
        if (size.Width >= minWidth && size.Height >= minHeight) return;
        Size grown = new(Math.Max(size.Width, minWidth), Math.Max(size.Height, minHeight));
        window.Resize(grown);
        // 变大后可能伸出屏幕，挪回工作区内
        if (workArea is not { } work) return;
        Point position = window.Position;
        Point moved = new(
            Math.Max(work.Left, Math.Min(position.X, work.Right - grown.Width)),
            Math.Max(work.Top, Math.Min(position.Y, work.Bottom - grown.Height)));
        if (moved != position) window.Position = moved;
    }

    static bool Fits(int step, Rect? workArea)
        => workArea is not { } work || (MinWidth * step / 100 <= work.Width && MinHeight * step / 100 <= work.Height);
}
