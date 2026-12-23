using AwAUI.Svg;

namespace KeyTrace.Native;

/// <summary>内置线性图标（Lucide 风格，24×24，描边随 currentColor）。</summary>
public static class AppIcons
{
    static SvgDocument Make(string body) =>
        SvgDocument.Parse($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\">{body}</svg>");

    /// <summary>KeyTrace 品牌徽标：K 形轨迹 + 白环粉芯轨迹节点（供品牌砖等放在强调色底上使用）。</summary>
    public static SvgDocument LogoMark => field ??= Make("""<path d="M7.95 5.93V18.08" stroke-width="2.85"/><polyline points="16.05 5.85 10.05 12 16.13 18.15" stroke-width="2.85"/><circle cx="16.13" cy="18.15" r="1.71" fill="currentColor" stroke="none"/><circle cx="16.13" cy="18.15" r="0.92" fill="#FF4FC8" stroke="none"/>""");

    public static SvgDocument Dashboard => field ??= Make("""<rect width="7" height="9" x="3" y="3" rx="1"/><rect width="7" height="5" x="14" y="3" rx="1"/><rect width="7" height="9" x="14" y="12" rx="1"/><rect width="7" height="5" x="3" y="16" rx="1"/>""");

    public static SvgDocument Keyboard => field ??= Make("""<path d="M10 8h.01"/><path d="M12 12h.01"/><path d="M14 8h.01"/><path d="M16 12h.01"/><path d="M18 8h.01"/><path d="M6 8h.01"/><path d="M7 16h10"/><path d="M8 12h.01"/><rect width="20" height="16" x="2" y="4" rx="2"/>""");

    public static SvgDocument Mouse => field ??= Make("""<rect x="5" y="2" width="14" height="20" rx="7"/><path d="M12 6v4"/>""");

    public static SvgDocument History => field ??= Make("""<path d="M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8"/><path d="M3 3v5h5"/><path d="M12 7v5l4 2"/>""");

    public static SvgDocument Settings => field ??= Make("""<path d="M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z"/><circle cx="12" cy="12" r="3"/>""");

    public static SvgDocument Sun => field ??= Make("""<circle cx="12" cy="12" r="4"/><path d="M12 2v2"/><path d="M12 20v2"/><path d="m4.93 4.93 1.41 1.41"/><path d="m17.66 17.66 1.41 1.41"/><path d="M2 12h2"/><path d="M20 12h2"/><path d="m6.34 17.66-1.41 1.41"/><path d="m19.07 4.93-1.41 1.41"/>""");

    public static SvgDocument Moon => field ??= Make("""<path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z"/>""");

    public static SvgDocument Monitor => field ??= Make("""<rect width="20" height="14" x="2" y="3" rx="2"/><line x1="8" x2="16" y1="21" y2="21"/><line x1="12" x2="12" y1="17" y2="21"/>""");

    public static SvgDocument Pause => field ??= Make("""<rect x="14" y="4" width="4" height="16" rx="1"/><rect x="6" y="4" width="4" height="16" rx="1"/>""");

    public static SvgDocument Play => field ??= Make("""<polygon points="6 3 20 12 6 21 6 3"/>""");

    public static SvgDocument Flame => field ??= Make("""<path d="M8.5 14.5A2.5 2.5 0 0 0 11 12c0-1.38-.5-2-1-3-1.072-2.143-.224-4.054 2-6 .5 2.5 2 4.9 4 6.5 2 1.6 3 3.5 3 5.5a7 7 0 1 1-14 0c0-1.153.433-2.294 1-3a2.5 2.5 0 0 0 2.5 2.5z"/>""");

    public static SvgDocument Activity => field ??= Make("""<polyline points="22 12 18 12 15 21 9 3 6 12 2 12"/>""");

    public static SvgDocument TrendingUp => field ??= Make("""<polyline points="22 7 13.5 15.5 8.5 10.5 2 17"/><polyline points="16 7 22 7 22 13"/>""");

    public static SvgDocument Trophy => field ??= Make("""<path d="M6 9H4.5a2.5 2.5 0 0 1 0-5H6"/><path d="M18 9h1.5a2.5 2.5 0 0 0 0-5H18"/><path d="M4 22h16"/><path d="M10 14.66V17c0 .55-.47.98-.97 1.21C7.85 18.75 7 20.24 7 22"/><path d="M14 14.66V17c0 .55.47.98.97 1.21C16.15 18.75 17 20.24 17 22"/><path d="M18 2H6v7a6 6 0 0 0 12 0V2Z"/>""");

    public static SvgDocument Clock => field ??= Make("""<circle cx="12" cy="12" r="10"/><polyline points="12 6 12 12 16 14"/>""");

    public static SvgDocument Trash => field ??= Make("""<path d="M3 6h18"/><path d="M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6"/><path d="M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2"/><line x1="10" x2="10" y1="11" y2="17"/><line x1="14" x2="14" y1="11" y2="17"/>""");

    public static SvgDocument FolderOpen => field ??= Make("""<path d="m6 14 1.5-2.9A2 2 0 0 1 9.24 10H20a2 2 0 0 1 1.94 2.5l-1.54 6a2 2 0 0 1-1.95 1.5H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h3.9a2 2 0 0 1 1.69.9l.81 1.2a2 2 0 0 0 1.67.9H18a2 2 0 0 1 2 2v2"/>""");

    public static SvgDocument Refresh => field ??= Make("""<path d="M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8"/><path d="M21 3v5h-5"/><path d="M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16"/><path d="M8 16H3v5"/>""");

    public static SvgDocument Info => field ??= Make("""<circle cx="12" cy="12" r="10"/><path d="M12 16v-4"/><path d="M12 8h.01"/>""");

    public static SvgDocument Check => field ??= Make("""<path d="M20 6 9 17l-5-5"/>""");

    public static SvgDocument CircleCheck => field ??= Make("""<circle cx="12" cy="12" r="10"/><path d="m9 12 2 2 4-4"/>""");

    public static SvgDocument Calendar => field ??= Make("""<path d="M8 2v4"/><path d="M16 2v4"/><rect width="18" height="18" x="3" y="4" rx="2"/><path d="M3 10h18"/>""");

    public static SvgDocument Move => field ??= Make("""<polyline points="5 9 2 12 5 15"/><polyline points="9 5 12 2 15 5"/><polyline points="15 19 12 22 9 19"/><polyline points="19 9 22 12 19 15"/><line x1="2" x2="22" y1="12" y2="12"/><line x1="12" x2="12" y1="2" y2="22"/>""");

    public static SvgDocument PointerClick => field ??= Make("""<path d="M14 4.1 12 6"/><path d="m5.1 8-2.9-.8"/><path d="m6 12-1.9 2"/><path d="M7.2 2.2 8 5.1"/><path d="M9.037 9.69a.498.498 0 0 1 .653-.653l11 4.5a.5.5 0 0 1-.074.949l-4.349 1.041a1 1 0 0 0-.74.739l-1.04 4.35a.5.5 0 0 1-.95.074z"/>""");

    public static SvgDocument Zap => field ??= Make("""<path d="M4 14a1 1 0 0 1-.78-1.63l9.9-10.2a.5.5 0 0 1 .86.46l-1.92 6.02A1 1 0 0 0 13 10h7a1 1 0 0 1 .78 1.63l-9.9 10.2a.5.5 0 0 1-.86-.46l1.92-6.02A1 1 0 0 0 11 14z"/>""");

    public static SvgDocument Alert => field ??= Make("""<path d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3"/><path d="M12 9v4"/><path d="M12 17h.01"/>""");

    public static SvgDocument HardDrive => field ??= Make("""<line x1="22" x2="2" y1="12" y2="12"/><path d="M5.45 5.11 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/><line x1="6" x2="6.01" y1="16" y2="16"/><line x1="10" x2="10.01" y1="16" y2="16"/>""");

    public static SvgDocument Power => field ??= Make("""<path d="M12 2v10"/><path d="M18.4 6.6a9 9 0 1 1-12.77.04"/>""");

    public static SvgDocument Sliders => field ??= Make("""<line x1="21" x2="14" y1="4" y2="4"/><line x1="10" x2="3" y1="4" y2="4"/><line x1="21" x2="12" y1="12" y2="12"/><line x1="8" x2="3" y1="12" y2="12"/><line x1="21" x2="16" y1="20" y2="20"/><line x1="12" x2="3" y1="20" y2="20"/><line x1="14" x2="14" y1="2" y2="6"/><line x1="8" x2="8" y1="10" y2="14"/><line x1="16" x2="16" y1="18" y2="22"/>""");

    public static SvgDocument Palette => field ??= Make("""<circle cx="13.5" cy="6.5" r=".5" fill="currentColor"/><circle cx="17.5" cy="10.5" r=".5" fill="currentColor"/><circle cx="8.5" cy="7.5" r=".5" fill="currentColor"/><circle cx="6.5" cy="12.5" r=".5" fill="currentColor"/><path d="M12 2C6.5 2 2 6.5 2 12s4.5 10 10 10c.926 0 1.648-.746 1.648-1.688 0-.437-.18-.835-.437-1.125-.29-.289-.438-.652-.438-1.125a1.64 1.64 0 0 1 1.668-1.668h1.996c3.051 0 5.555-2.503 5.555-5.554C21.965 6.012 17.461 2 12 2z"/>""");

    public static SvgDocument Sparkles => field ??= Make("""<path d="M9.937 15.5A2 2 0 0 0 8.5 14.063l-6.135-1.582a.5.5 0 0 1 0-.962L8.5 9.936A2 2 0 0 0 9.937 8.5l1.582-6.135a.5.5 0 0 1 .963 0L14.063 8.5A2 2 0 0 0 15.5 9.937l6.135 1.581a.5.5 0 0 1 0 .964L15.5 14.063a2 2 0 0 0-1.437 1.437l-1.582 6.135a.5.5 0 0 1-.963 0z"/><path d="M20 3v4"/><path d="M22 5h-4"/>""");

    public static SvgDocument ArrowUp => field ??= Make("""<path d="m5 12 7-7 7 7"/><path d="M12 19V5"/>""");

    public static SvgDocument ArrowDown => field ??= Make("""<path d="M12 5v14"/><path d="m19 12-7 7-7-7"/>""");

    public static SvgDocument Search => field ??= Make("""<circle cx="11" cy="11" r="8"/><path d="m21 21-4.3-4.3"/>""");

    public static SvgDocument X => field ??= Make("""<path d="M18 6 6 18"/><path d="m6 6 12 12"/>""");

    public static SvgDocument ChevronLeft => field ??= Make("""<path d="m15 18-6-6 6-6"/>""");

    public static SvgDocument ChevronRight => field ??= Make("""<path d="m9 18 6-6-6-6"/>""");

    public static SvgDocument Download => field ??= Make("""<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="7 10 12 15 17 10"/><line x1="12" x2="12" y1="15" y2="3"/>""");

    public static SvgDocument Upload => field ??= Make("""<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="17 8 12 3 7 8"/><line x1="12" x2="12" y1="3" y2="15"/>""");

    public static SvgDocument Database => field ??= Make("""<ellipse cx="12" cy="5" rx="9" ry="3"/><path d="M3 5V19A9 3 0 0 0 21 19V5"/><path d="M3 12A9 3 0 0 0 21 12"/>""");

    public static SvgDocument Plus => field ??= Make("""<path d="M5 12h14"/><path d="M12 5v14"/>""");

    public static SvgDocument Shield => field ??= Make("""<path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z"/>""");

    public static SvgDocument Target => field ??= Make("""<circle cx="12" cy="12" r="10"/><circle cx="12" cy="12" r="6"/><circle cx="12" cy="12" r="2"/>""");

    public static SvgDocument KeyboardOff => field ??= Make("""<path d="M 20 4 A2 2 0 0 1 22 6"/><path d="M 22 6 L 22 16.41"/><path d="M 7 16 L 16 16"/><path d="M 9.69 4 L 20 4"/><path d="M14 8h.01"/><path d="M18 8h.01"/><path d="m2 2 20 20"/><path d="M20 20H4a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2"/><path d="M6 8h.01"/><path d="M8 12h.01"/>""");
}
