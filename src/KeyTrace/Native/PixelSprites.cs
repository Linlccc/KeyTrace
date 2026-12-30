using System.Globalization;
using System.Text;
using AwAUI.Svg;

namespace KeyTrace.Native;

public sealed record MonsterKind(string Name, SvgDocument Sprite);

/// <summary>16×16 多色像素精灵：角色与怪物。每个字符对应调色板中的一种颜色，“.” 为透明。</summary>
public static class PixelSprites
{
    static readonly Dictionary<char, string> s_palette = new()
    {
        ['k'] = "#1a1a2e", ['w'] = "#f4f1e8", ['p'] = "#8d91a3", ['q'] = "#3a3a55",
        ['s'] = "#bfe3d0", ['S'] = "#6fb7a5", ['d'] = "#3d8078",
        ['y'] = "#ffe6a3", ['Y'] = "#f2c14e", ['g'] = "#c98a3a",
        ['c'] = "#ffb08a", ['C'] = "#e86a5a", ['r'] = "#b23a48", ['R'] = "#6e2740",
        ['l'] = "#d4e39a", ['L'] = "#94b86a", ['e'] = "#5a8055",
    };

    static readonly string[] s_hero =
    [
        "................",
        "....kkkkkkkk....",
        "...kwwwwwwwwk...",
        "...kwHHHHHHwk...",
        "...kHHHHHHHHk...",
        "...kyyyyyyyyk...",
        "...kykyyyykyk...",
        "...kyyyyyyyyk...",
        "....kkkkkkkk....",
        "..kkHHHHHHHHkk..",
        ".kykHHwwwwHHkyk.",
        ".kkkHHwHHwHHkkk.",
        "....kHHHHHHk....",
        "....kqqkkqqk....",
        "....kqqkkqqk....",
        "....kkk..kkk....",
    ];

    static readonly MonsterKind s_dragon = new("键龙", Make(
        "..kk........kk..",
        "..kYk......kYk..",
        "..kYYkkkkkkYYk..",
        "..kkCCCCCCCCkk..",
        ".kCCCCCCCCCCCCk.",
        ".kCkkCCCCCCkkCk.",
        ".kCkykCCCCkykCk.",
        ".kCCkkCCCCkkCCk.",
        ".kCCCCCCCCCCCrk.",
        "kkkCCkCCCCkCCkkk",
        "krkCCCCCCCCCCkrk",
        "krkkwkwkkwkwkkrk",
        "krrkyyyyyyyykrrk",
        ".krkgyyyyyygkrk.",
        "..kkkkkkkkkkkk..",
        "................"));

    static readonly MonsterKind[] s_monsters =
    [
        new("史莱姆", Make(
            "................",
            "................",
            "................",
            ".....kkkkkk.....",
            "...kkssssSSkk...",
            "..kssssSSSSSSk..",
            "..kswsSSSSSSSk..",
            ".ksSSSSSSSSSSdk.",
            ".kSSkkSSSkkSSdk.",
            ".kSSkwSSSkwSSdk.",
            ".kSSkkSSSkkSSdk.",
            ".kSSSSSSSSSSddk.",
            ".kSScSkkkScSddk.",
            ".kdSSSSSSSSdddk.",
            "..kkdddddddkkk..",
            "....kkkkkkkk....")),
        new("毒蘑菇", Make(
            "................",
            ".....kkkkkk.....",
            "...kkCCCCCCkk...",
            "..kCCwwCCCCCCk..",
            ".kCCCwwCCCwwCrk.",
            ".kCCCCCCCCwwCrk.",
            "kCwwCCCCCCCCCrrk",
            "kCwwCCCwwCCCCrrk",
            "krCCCCCwwCCCrrrk",
            ".kkkkkkkkkkkkkk.",
            "...kyyyyyyyyk...",
            "...kykyyyykyk...",
            "...kykyyyykyk...",
            "...kyycyycyyk...",
            "...kyyykkyyyk...",
            "....kkkkkkkk....")),
        new("暗夜蝠", Make(
            "................",
            "................",
            "kk............kk",
            "krk..k....k..krk",
            "krrk.kk..kk.krrk",
            "krrrkkrkkrkkrrrk",
            "krRrrrrrrrrrrRrk",
            "krRRrywrrywrRRrk",
            ".krRrykrrykrRrk.",
            ".krRrrrrrrrrRrk.",
            "..kkrrwrrwrrkk..",
            "....krrrrrrk....",
            ".....kRRRRk.....",
            "......kkkk......",
            "................",
            "................")),
        new("幽灵", Make(
            "................",
            ".....kkkkkk.....",
            "....kwwwwwwk....",
            "...kwwwwwwwwk...",
            "..kwwwwwwwwwwk..",
            "..kwwkkwwkkwwk..",
            "..kwwkkwwkkwwk..",
            "..kwwwwwwwwwwk..",
            "..kwccwkkwccwk..",
            "..kwwwwkkwwwpk..",
            "..kwwwwwwwwwpk..",
            "..kwwwwwwwwppk..",
            "..kwwwwwwwwppk..",
            "..kwpkwwpkwppk..",
            "..kkk.kkk.kkkk..",
            "................")),
        new("甲壳虫", Make(
            "...k........k...",
            "....k......k....",
            "....kkkkkkkk....",
            "...kqqqqqqqqk...",
            "...kqywqqywqk...",
            "kk.kqqqqqqqqk.kk",
            "..kkkkkkkkkkkk..",
            ".kkLLLLkkLLLekk.",
            "..kLlLLkkLLLek..",
            "kkkLLLLkkLLLekkk",
            "..kLLkLkkLkLek..",
            "..kLLLLkkLLeek..",
            ".kkLLLLkkLLeekk.",
            "kk.keLLkkLeek.kk",
            "....kkkkkkkk....",
            "................")),
    ];

    static readonly Dictionary<string, SvgDocument> s_heroes = [];

    static SvgDocument Make(params string[] rows)
    {
        StringBuilder svg = new("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"16\" height=\"16\" viewBox=\"0 0 16 16\" shape-rendering=\"crispEdges\">");
        for (int y = 0; y < rows.Length; y++)
        {
            string row = rows[y];
            for (int x = 0; x < row.Length;)
            {
                int start = x;
                char color = row[x];
                while (x < row.Length && row[x] == color) x++;
                if (color != '.')
                    svg.Append(CultureInfo.InvariantCulture, $"<path fill=\"{s_palette[color]}\" d=\"M{start} {y}h{x - start}v1h-{x - start}z\"/>");
            }
        }
        return SvgDocument.Parse(svg.Append("</svg>").ToString());
    }

    /// <summary>角色形象，护甲颜色随等级变化。</summary>
    public static SvgDocument Hero(int level)
    {
        string armor = level switch
        {
            < 10 => "#6fb7a5",
            < 30 => "#94b86a",
            < 60 => "#e86a5a",
            _ => "#f2c14e",
        };
        if (s_heroes.TryGetValue(armor, out SvgDocument? sprite)) return sprite;
        s_palette['H'] = armor;
        return s_heroes[armor] = Make(s_hero);
    }

    public static MonsterKind Monster(BattleState battle)
        => battle.IsBoss ? s_dragon : s_monsters[(battle.Index - battle.Index / 5) % s_monsters.Length];
}
