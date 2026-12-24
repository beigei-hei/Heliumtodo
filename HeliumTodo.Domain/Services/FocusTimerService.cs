namespace HeliumTodo.Domain.Services;

/// <summary>计时器当前处于哪个阶段。</summary>
public enum FocusPhase
{
    /// <summary>空闲（没有在专注）。</summary>
    Idle = 0,
    /// <summary>正在专注。</summary>
    Focusing = 1,
    /// <summary>正在休息。</summary>
    Break = 2,
    /// <summary>已暂停（可能是专注暂停，也可能是休息暂停）。</summary>
    Paused = 3,
}

public sealed class FocusTimerService
{
    private readonly List<TimeSpan> _completedFocusDurations = new();

    /// <summary>最近一次专注的计划时长。休息阶段会临时改写 PlannedDuration，
    /// 回到空闲时要还原成它，否则 Remaining/Progress 会把休息时长当成一轮的长度。</summary>
    private TimeSpan _lastFocusDuration = TimeSpan.FromMinutes(25);

    /// <summary>当前阶段。</summary>
    public FocusPhase Phase { get; private set; } = FocusPhase.Idle;

    /// <summary>这一轮计划多久（专注阶段代表专注时长，休息阶段代表休息时长）。</summary>
    public TimeSpan PlannedDuration { get; private set; } = TimeSpan.FromMinutes(25);

    /// <summary>这一轮实际已经过了多久（专注和休息共用，暂停时不计）。</summary>
    public TimeSpan Elapsed { get; private set; } = TimeSpan.Zero;

    /// <summary>正在专注的标题。</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>正在推进的待办 Id（可为空）。</summary>
    public int? TodoId { get; private set; }

    /// <summary>被打扰的次数（切出窗口、暂停都算）。</summary>
    public int InterruptionCount { get; private set; }

    /// <summary>剩余时间（不会小于 0）。</summary>
    public TimeSpan Remaining
    {
        get
        {
            var remain = PlannedDuration - Elapsed;
            return remain < TimeSpan.Zero ? TimeSpan.Zero : remain;
        }
    }

    /// <summary>进度 0.0–1.0（画圆环进度条用）。</summary>
    public double Progress
    {
        get
        {
            if (PlannedDuration <= TimeSpan.Zero) return 0;
            var ratio = Elapsed.TotalSeconds / PlannedDuration.TotalSeconds;
            return Math.Clamp(ratio, 0, 1);
        }
    }

    /// <summary>是否正在跑（只有正在跑才需要界面刷新）。</summary>
    public bool IsActive => Phase is FocusPhase.Focusing or FocusPhase.Break;

    /// <summary>今天累计完成的专注时长。</summary>
    public TimeSpan TodayTotal { get; private set; } = TimeSpan.Zero;

    /// <summary>今天完成了几次专注。</summary>
    public int TodaySessionCount => _completedFocusDurations.Count;

    // ── 新增：长休息周期配置 ──
    public TimeSpan ShortBreakDuration { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan LongBreakDuration { get; set; } = TimeSpan.FromMinutes(15);
    public int CyclesBeforeLongBreak { get; set; } = 4;
    public int CompletedCyclesInRound { get; private set; } = 0;

    // ── 新增：用于记录暂停前的状态，防止休息暂停后点继续变回专注 ──
    private FocusPhase _phaseBeforePause = FocusPhase.Idle;

    /// <summary>每次状态变化都会触发，界面据此刷新。</summary>
    public event EventHandler? StateChanged;

    /// <summary>每一轮专注正常结束时触发（用来存数据库、发通知）。</summary>
    public event EventHandler<FocusCompletedEventArgs>? FocusCompleted;

    /// <summary>休息结束（或跳过）时触发，通知 UI 回到空闲状态。</summary>
    public event EventHandler? BreakCompleted;

    public void Start(TimeSpan plannedDuration, string title = "", int? todoId = null, TimeSpan? carryElapsed = null)
    {
        PlannedDuration = plannedDuration <= TimeSpan.Zero ? TimeSpan.FromMinutes(25) : plannedDuration;
        _lastFocusDuration = PlannedDuration;
        Title = title;
        TodoId = todoId;
        Elapsed = carryElapsed ?? TimeSpan.Zero;
        InterruptionCount = 0;
        Phase = FocusPhase.Focusing;
        RaiseStateChanged();
    }

    public void Pause()
    {
        if (!IsActive) return;

        _phaseBeforePause = Phase; // 记住暂停前是专注还是休息
        Phase = FocusPhase.Paused;
        InterruptionCount++;
        RaiseStateChanged();
    }

    public void Resume()
    {
        if (Phase != FocusPhase.Paused) return;

        Phase = _phaseBeforePause; // 恢复到暂停前的状态
        RaiseStateChanged();
    }

    public FocusCompletedEventArgs? Abandon()
    {
        if (Phase == FocusPhase.Idle) return null;

        var result = new FocusCompletedEventArgs(
            Title, TodoId, PlannedDuration, Elapsed, InterruptionCount, Completed: false);

        ResetToIdle();
        RaiseStateChanged();
        return result;
    }

    /// <summary>
    /// 由界面定时调用。核心状态机：同时处理专注和休息的倒计时。
    /// </summary>
    public void Tick(TimeSpan delta)
    {
        // 只有专注和休息阶段需要跑计时
        if (Phase != FocusPhase.Focusing && Phase != FocusPhase.Break) 
            return;

        Elapsed += delta;

        // 1. 专注阶段结束
        if (Phase == FocusPhase.Focusing && Elapsed >= PlannedDuration)
        {
            Elapsed = PlannedDuration;
            CompleteFocus();
            return;
        }

        // 2. 休息阶段结束
        if (Phase == FocusPhase.Break && Elapsed >= PlannedDuration)
        {
            Elapsed = PlannedDuration;
            FinishBreak();
            return;
        }

        RaiseStateChanged();
    }

    /// <summary>手动进入休息阶段（比如 UI 上点了“跳过专注直接休息”）。</summary>
    public void StartBreak(TimeSpan breakDuration)
    {
        PlannedDuration = breakDuration;
        Elapsed = TimeSpan.Zero;
        Phase = FocusPhase.Break;
        RaiseStateChanged();
    }

    public void SkipBreak()
    {
        if (Phase != FocusPhase.Break) return;
        FinishBreak();
    }

    public void RegisterInterruption()
    {
        InterruptionCount++;
        RaiseStateChanged();
    }

    public void SeedTodayTotal(TimeSpan total, int sessionCount)
    {
        TodayTotal = total;
        _completedFocusDurations.Clear();
        for (int i = 0; i < sessionCount; i++)
        {
            _completedFocusDurations.Add(TimeSpan.Zero);
        }
        RaiseStateChanged();
    }

    private void CompleteFocus()
    {
        var completed = new FocusCompletedEventArgs(
            Title, TodoId, PlannedDuration, Elapsed, InterruptionCount, Completed: true);

        _completedFocusDurations.Add(Elapsed);
        TodayTotal += Elapsed;
        CompletedCyclesInRound++;

        // 判断进入长休息还是短休息
        if (CompletedCyclesInRound >= CyclesBeforeLongBreak)
        {
            StartBreak(LongBreakDuration);
            CompletedCyclesInRound = 0; // 进入下一轮
        }
        else
        {
            StartBreak(ShortBreakDuration);
        }

        FocusCompleted?.Invoke(this, completed); // 触发事件让 UI 存库
    }

    private void FinishBreak()
    {
        ResetToIdle();
        RaiseStateChanged();
        BreakCompleted?.Invoke(this, EventArgs.Empty);
    }

    private void ResetToIdle()
    {
        Phase = FocusPhase.Idle;
        Elapsed = TimeSpan.Zero;
        InterruptionCount = 0;
        Title = string.Empty;
        TodoId = null;
        PlannedDuration = _lastFocusDuration;
    }

    private void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>一次专注结束时的信息。</summary>
public sealed record FocusCompletedEventArgs(
    string Title,
    int? TodoId,
    TimeSpan PlannedDuration,
    TimeSpan ActualDuration,
    int InterruptionCount,
    bool Completed);