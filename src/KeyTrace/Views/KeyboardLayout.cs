using System.Globalization;
using AwAUI.UI;
using KeyTrace.Native;

namespace KeyTrace.Views;

/// <summary>104 键布局的公共排版（实时页与键盘页共用），键帽外观由调用方决定。</summary>
public static class KeyboardLayout
{
    /// <summary>键与键之间的间距，与样式表中 .kb-row 的 gap 一致。</summary>
    const double KeyGap = 4;

    /// <summary>主键区宽度（键位单位）。</summary>
    const double MainUnits = 15;

    public static Node Build(double unit, double sectionGap, Func<KeyCap, ElementNode> renderCap)
    {
        Div functionRow = new() { Class = "kb-row" };
        // Esc 与 F1–F12 两端对齐主键区，三处组间距平分剩余宽度；最后一组与编辑键区左对齐
        double functionKeys = KeyCatalog.FunctionRow.Take(KeyCatalog.FunctionRow.Count - 1).Sum(group => group.Caps.Count);
        double groupGap = (MainUnits - functionKeys) * unit / (KeyCatalog.FunctionRow.Count - 2);
        for (int i = 0; i < KeyCatalog.FunctionRow.Count; i++)
        {
            KeyGroup group = KeyCatalog.FunctionRow[i];
            double margin = i == 0 ? 0 : i == KeyCatalog.FunctionRow.Count - 1 ? sectionGap + KeyGap : groupGap;
            functionRow.Children.Add(new Div
            {
                Key = group.Id,
                Class = "kb-row",
                Style = "margin-left:" + Px(margin),
                Children = [.. group.Caps.Select(Cap)],
            });
        }

        Div numpad = new()
        {
            Class = "kb-row",
            Children = [Column(KeyCatalog.NumpadMainRows), new Div { Class = "kb-col", Children = [.. KeyCatalog.NumpadTallColumn.Select(Cap)] }],
        };
        Div main = new()
        {
            Class = "kb-row",
            Children = [Column(KeyCatalog.MainRows), Gap(), Column(KeyCatalog.NavRows), Gap(), numpad],
        };
        return new Div { Class = "kb-board", Children = [functionRow, main] };

        Div Column(IReadOnlyList<IReadOnlyList<KeyCap?>> rows) => new()
        {
            Class = "kb-col",
            Children = [.. rows.Select(row => new Div { Class = "kb-row", Children = [.. row.Select(cap => cap is null ? Spacer() : Cap(cap))] })],
        };

        Div Gap() => new() { Class = "shrink-0", Style = "width:" + Px(sectionGap) };

        Node Spacer() => new Div { Class = "shrink-0", Style = Size(1, 1) };

        Node Cap(KeyCap cap)
        {
            ElementNode node = renderCap(cap);
            node.Key = cap.Id;
            node.Style = Size(cap.WidthUnits, cap.HeightUnits);
            return node;
        }

        string Size(double width, double height) => $"width:{Px(width * unit - KeyGap)};height:{Px(height * unit - KeyGap)}";
    }

    static string Px(double value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "px";
}
