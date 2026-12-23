using System;
using System.IO;
using AwAUI.Text;

namespace KeyTrace.Services;

/// <summary>内置像素字体 Fusion Pixel 12px Proportional（简体中文）的注册与字体栈。</summary>
public static class AppFonts
{
    public const string Family = "Fusion Pixel 12px Prop zh-Hans";
    public const string Stack = "\"Fusion Pixel 12px Prop zh-Hans\", sans-serif";

    const string ResourceName = "KeyTrace.Assets.fusion-pixel-12px-proportional-zh_hans.otf";
    static ReadOnlyMemory<byte>? s_data;

    public static void Register(FontManager? fonts)
    {
        if (fonts is null) return;
        foreach (string family in fonts.FamilyNames)
            if (string.Equals(family, Family, StringComparison.Ordinal)) return;
        if (s_data is null)
        {
            using Stream stream = typeof(AppFonts).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException("Embedded pixel font is missing: " + ResourceName);
            using MemoryStream buffer = new();
            stream.CopyTo(buffer);
            s_data = buffer.ToArray();
        }
        fonts.Register(FontSource.FromMemory(s_data.Value, 0));
    }
}
