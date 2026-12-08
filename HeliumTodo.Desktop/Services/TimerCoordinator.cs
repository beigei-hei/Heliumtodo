using System;
using Avalonia.Threading;
using HeliumTodo.Domain.Services;

namespace HeliumTodo.Desktop.Services;

/// <summary>
/// 全局唯一的 UI 定时器协调器。
/// 负责驱动 FocusTimerService，并向所有订阅者广播状态更新。
/// </summary>
public sealed class TimerCoordinator
{
    private readonly DispatcherTimer _uiTimer;
    private FocusTimerService? _currentFocusTimer;
    private DateTime _lastTick;

    /// <summary>每次 UI 定时器触发时（250ms一次），通知外部更新界面。</summary>
    public event EventHandler? Tick;

    /// <summary>当底层的 FocusTimerService 状态发生改变（如专注结束进入休息）时触发。</summary>
    public event EventHandler? TimerStateChanged;

    public TimerCoordinator()
    {
        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _uiTimer.Tick += OnUiTick;
    }

    /// <summary>开始驱动指定的 FocusTimerService。</summary>
    public void Start(FocusTimerService timer)
    {
        if (_currentFocusTimer != null)
        {
            _currentFocusTimer.StateChanged -= OnDomainStateChanged;
        }

        _currentFocusTimer = timer;
        _currentFocusTimer.StateChanged += OnDomainStateChanged;

        _lastTick = DateTime.Now;
        _uiTimer.Start();
    }

    /// <summary>停止定时器驱动。</summary>
    public void Stop()
    {
        _uiTimer.Stop();
        if (_currentFocusTimer != null)
        {
            _currentFocusTimer.StateChanged -= OnDomainStateChanged;
            _currentFocusTimer = null;
        }
        // 强制通知一次，确保界面刷新到最终状态
        Tick?.Invoke(this, EventArgs.Empty);
    }

    private void OnUiTick(object? sender, EventArgs e)
    {
        if (_currentFocusTimer == null) return;

        var now = DateTime.Now;
        var delta = now - _lastTick;
        _lastTick = now;

        // 防止电脑休眠后醒来一次性补上几个小时
        if (delta > TimeSpan.FromSeconds(5))
        {
            delta = TimeSpan.FromMilliseconds(250);
        }

        _currentFocusTimer.Tick(delta);
        
        // 定时器 Time 滴答，通知界面刷新
        Tick?.Invoke(this, EventArgs.Empty);
    }

    private void OnDomainStateChanged(object? sender, EventArgs e)
    {
        // Domain 层状态变化（如专注完成、进入休息），通知外部
        TimerStateChanged?.Invoke(this, EventArgs.Empty);
    }
}