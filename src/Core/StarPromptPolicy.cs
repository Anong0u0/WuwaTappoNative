using System;

namespace WuwatappoNative.Core;

/// <summary>
/// 右下角 Star 提示的触发策略：按“启动过的本地自然日”计数，而不是按安装时长。
/// 用户连续使用两天后提示一次；同一天多次启动只算一天。
/// </summary>
public static class StarPromptPolicy
{
    public const int RequiredUseDays = 2;

    /// <summary>
    /// 启动时调用：先记录今天的使用，再处理“旧版本首次升级”场景。
    /// 旧配置升级到带 Star 提示的版本时立即触发一次；全新安装仍按使用天数等待。
    /// 标记写入后，后续升级不会再次强制触发。
    /// </summary>
    public static void Bootstrap(Settings cfg, bool existingInstall, DateTime now)
    {
        RecordUse(cfg, now);
        if (cfg.StarPromptUpgradeChecked) return;
        cfg.StarPromptUpgradeChecked = true;
        if (existingInstall && !cfg.StarPromptDone)
            cfg.StarPromptUseDays = Math.Max(cfg.StarPromptUseDays, RequiredUseDays);
    }

    /// <summary>记录今天的使用；返回是否是新的一天。跨天只增加一次。</summary>
    public static bool RecordUse(Settings cfg, DateTime now)
    {
        string today = now.ToString("yyyy-MM-dd");
        if (string.Equals(cfg.StarPromptLastUseDate, today, StringComparison.Ordinal))
            return false;
        cfg.StarPromptLastUseDate = today;
        if (cfg.StarPromptUseDays < int.MaxValue)
            cfg.StarPromptUseDays++;
        return true;
    }

    /// <summary>是否应该展示 Star 提示。处理过或使用天数不足时为 false。</summary>
    public static bool IsDue(Settings cfg)
        => !cfg.StarPromptDone && cfg.StarPromptUseDays >= RequiredUseDays;
}
