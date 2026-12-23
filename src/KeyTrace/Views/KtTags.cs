using AwA.Arc;

namespace KeyTrace.Views;

/// <summary>将 Arc 徽章语义映射为 KeyTrace 的方形标签样式。</summary>
static class KtTags
{
    public static string Class(BadgeVariant variant) => variant switch
    {
        BadgeVariant.Accent => "kt-tag kt-tag-accent",
        BadgeVariant.Success => "kt-tag kt-tag-success",
        BadgeVariant.Warning => "kt-tag kt-tag-warning",
        BadgeVariant.Danger => "kt-tag kt-tag-danger",
        BadgeVariant.Secondary => "kt-tag kt-tag-neutral",
        _ => "kt-tag",
    };
}
