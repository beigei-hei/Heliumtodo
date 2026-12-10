// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

namespace HeliumTodo.Domain.Windowing;


public static class WindowTransitionPolicy
{
    /// <summary>过渡动画的总时长（毫秒）。</summary>
    public const int DurationMs = 180;

    /// <summary>一次过渡至少要有的动画帧数，少于这个数就算"跳变"。</summary>
    public const int MinFrames = 10;

    /// <summary>尾部帧（P95）允许是中位数的多少倍（超过就是卡顿）。</summary>
    public const double MaxFrameIntervalFactor = 2.0;

    /// <summary>孤立的单帧尖峰允许是 <see cref="MaxFrameIntervalFactor"/> 的几倍。</summary>
    public const double MaxSingleFrameFactor = 4.0;


    /// <summary>
    /// 尾部帧是否可接受：P95 不能超过中位数的两倍。
    ///
    /// 为什么比较倍率而不是绝对值：无头环境和 GPU 环境的绝对毫秒差得很远
    /// （同一个界面 1.4 ms vs 45 ms），但"匀不匀"是同一个标准 ——
    /// 用户感觉到的是忽快忽慢，不是平均帧率。
    /// </summary>
    /// <param name="p50Ms">帧间隔中位数（毫秒）。</param>
    /// <param name="p95Ms">帧间隔 P95（毫秒）。</param>
    public static bool IsFramePacingAcceptable(double p50Ms, double p95Ms)
    {
        if (p50Ms <= 0)
        {
            return false;
        }

        return p95Ms <= p50Ms * MaxFrameIntervalFactor;
    }

    /// <summary>
    /// 最慢的一帧有没有离谱到"肉眼一定看得见"：允许到中位数的
    /// <see cref="MaxSingleFrameFactor"/> 倍，再多就不只是噪声了。
    /// </summary>
    /// <param name="p50Ms">帧间隔中位数（毫秒）。</param>
    /// <param name="worstMs">最慢一帧（毫秒）。</param>
    public static bool IsWorstFrameAcceptable(double p50Ms, double worstMs)
    {
        if (p50Ms <= 0)
        {
            return false;
        }

        return worstMs <= p50Ms * MaxSingleFrameFactor;
    }

    /// <summary>
    /// 按目标时长算出"每帧应该隔多久"（60 Hz 下就是 16.7 ms）。
    /// 动画循环用它做自检，实际驱动源是 RequestAnimationFrame。
    /// </summary>
    public static double FrameIntervalMs(int durationMs, int frames = MinFrames)
    {
        if (durationMs <= 0 || frames <= 0)
        {
            return 0;
        }

        return (double)durationMs / frames;
    }

    /// <summary>开场淡入最少要有几帧。</summary>
    /// <remarks>
    /// 冷启动时第一帧到第二帧之间可能隔 170 ms 以上（首次布局 + 字体光栅化 + 首次出图），
    /// 如果进度按真实时间走，第二帧就已经 progress=1，淡出变成"闪一下"。
    /// 所以单帧进度不许超过 1/5：帧慢了就把动画拉长，而不是一次跳到终点。
    /// </remarks>
    public const int MinIntroFrames = 5;

    /// <summary>单帧最多推进多少进度（= 1 / <see cref="MinIntroFrames"/>）。</summary>
    public const double IntroMaxProgressStep = 1.0 / MinIntroFrames;

    /// <summary>
    /// 把这一帧的原始进度夹到「上一帧 + 单帧步进上限」以内，保证至少走
    /// <see cref="MinIntroFrames"/> 帧、且不会倒退。
    /// </summary>
    /// <param name="previous">上一帧已经播到的进度（0~1）。</param>
    /// <param name="raw">按真实时间算出来的进度（0~1）。</param>
    public static double ClampIntroProgress(double previous, double raw)
    {
        var floor = Math.Clamp(previous, 0, 1);
        var target = Math.Clamp(raw, 0, 1);

        if (target <= floor)
        {
            return floor;
        }

        return Math.Min(target, floor + IntroMaxProgressStep);
    }
}