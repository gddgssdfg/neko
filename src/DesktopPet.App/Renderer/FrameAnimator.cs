using DesktopPet.Core;

namespace DesktopPet.App.Renderer;

/// <summary>
/// 帧动画计时器。按状态帧率推进帧索引。
/// 空闲时用低频计时，播放动作时恢复高频。
/// </summary>
public sealed class FrameAnimator
{
    private SpriteState? _state;
    private int _frame;
    private double _accumulator;

    public SpriteState? State => _state;
    public int FrameIndex => _frame;
    public bool Loop { get; set; } = true;
    public bool IsComplete { get; private set; }

    /// <summary>当前状态的播放倍率（加速/减速）</summary>
    public double Playback { get; set; } = 1.0;

    public (int Index, double Opacity)? GetFrameBlend()
    {
        if (_state is not { SmoothFrames: true } state || IsComplete || Playback <= 0 ||
            state.Fps <= 0 || (!Loop && _frame == state.Frames.Length - 1) ||
            state.Frames.Length < 2)
            return null;

        var hasDurations = state.FrameDurations.Count == state.Frames.Length;
        var duration = hasDurations ? state.FrameDurations[_frame] : 1 / state.Fps;
        var elapsed = hasDurations ? _accumulator : _accumulator / state.Fps;
        var window = Math.Min(duration * .6, .08);
        var progress = Math.Clamp((elapsed - (duration - window)) / window, 0, 1);
        if (progress <= 0) return null;
        return ((_frame + 1) % state.Frames.Length, progress * progress * (3 - 2 * progress));
    }

    /// <summary>切换状态并重置帧计时</summary>
    public void SetState(SpriteState? state) => SetState(state, restart: false);

    public void SetState(SpriteState? state, bool restart)
    {
        if (_state == state && !restart) return;
        _state = state;
        _frame = 0;
        _accumulator = 0;
        IsComplete = false;
    }

    /// <summary>作者逐帧检查：定位后清除累计时间，从所选帧继续播放。</summary>
    public void SeekFrame(int frame)
    {
        if (_state is null || _state.Frames.Length == 0) return;
        _frame = Math.Clamp(frame, 0, _state.Frames.Length - 1);
        _accumulator = 0;
        IsComplete = false;
    }

    /// <summary>推进一帧。delta 秒。返回是否需要重绘。</summary>
    public bool Tick(TimeSpan delta)
    {
        if (_state is null || _state.Frames.Length == 0 || IsComplete) return false;

        var fps = _state.Fps * Playback;
        if (!double.IsFinite(fps) || fps <= 0 || delta <= TimeSpan.Zero) return false;

        if (_state.FrameDurations.Count == _state.Frames.Length)
        {
            // Keep elapsed time in seconds for uneven holds. Reduce whole cycles before
            // walking frames so a long suspend never creates an unbounded catch-up loop.
            _accumulator += delta.TotalSeconds * Playback;
            if (!double.IsFinite(_accumulator)) { _accumulator = 0; return false; }
            var previous = _frame;
            if (Loop) _accumulator %= _state.FrameDurations.Sum();
            for (var steps = 0; steps < _state.Frames.Length && _accumulator >= _state.FrameDurations[_frame]; steps++)
            {
                _accumulator -= _state.FrameDurations[_frame];
                if (_frame == _state.Frames.Length - 1)
                {
                    if (!Loop) { IsComplete = true; _accumulator = 0; break; }
                    _frame = 0;
                }
                else _frame++;
            }
            return previous != _frame || IsComplete;
        }

        _accumulator += delta.TotalSeconds * fps;
        // Reduce in floating point before converting: resume after sleep must not overflow int
        // or leave a backlog that keeps spinning through complete cycles on every subsequent tick.
        if (!double.IsFinite(_accumulator)) { _accumulator = 0; return false; }
        var wholeFrames = Math.Floor(_accumulator);
        if (wholeFrames < 1) return false;
        _accumulator -= wholeFrames;
        if (!Loop)
        {
            var previous = _frame;
            var remaining = _state.Frames.Length - 1 - _frame;
            if (wholeFrames > remaining) IsComplete = true;
            _frame += (int)Math.Min(wholeFrames, remaining);
            return _frame != previous || IsComplete;
        }
        var step = (int)(wholeFrames % _state.Frames.Length);
        if (step == 0) return false;
        _frame = (_frame + step) % _state.Frames.Length;
        return true;
    }
}
