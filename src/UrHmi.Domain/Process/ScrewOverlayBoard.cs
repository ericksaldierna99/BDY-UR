namespace UrHmi.Domain.Process;

/// <summary>
/// Latches a Spin result onto the current <c>HMI_BOLT_TRACKER</c> screw.
/// Grey until that screw is current or has a result. Yellow while current
/// and waiting. Green only when torque, angle, and depth are all in range.
/// </summary>
public sealed class ScrewOverlayBoard
{
    private readonly ScrewOverlayKind[] _kinds = CreatePending();
    private int _current;
    private bool _latched;
    private (double Torque, double Angle, double Depth)? _baseline;
    private (double Torque, double Angle, double Depth)? _lastSample;

    public IReadOnlyList<ScrewOverlayKind> Kinds => _kinds;

    public int CurrentScrew => _current;

    public void Apply(int bolt, TighteningSnapshot tightening, ScrewLimits limits)
    {
        ArgumentNullException.ThrowIfNull(tightening);
        ArgumentNullException.ThrowIfNull(limits);

        var sample = TrySample(tightening);

        if (bolt is < 1 or > ScrewOverlayLayout.Count)
        {
            if (_current != 0)
            {
                Reset();
            }

            _lastSample = sample;
            return;
        }

        if (bolt != _current)
        {
            if (bolt == 1 && _current > 1)
            {
                Reset();
            }

            _current = bolt;
            _baseline = _lastSample;
            _latched = false;
            PaintCurrent();
        }

        if (!_latched
            && sample is { } values
            && (_baseline is null || _baseline != values))
        {
            _kinds[bolt - 1] = limits.AllInRange(values.Torque, values.Angle, values.Depth)
                ? ScrewOverlayKind.Pass
                : ScrewOverlayKind.Fail;
            _latched = true;
            _baseline = values;
            _lastSample = sample;
            return;
        }

        PaintCurrent();
        _lastSample = sample;
    }

    private void PaintCurrent()
    {
        for (var i = 0; i < _kinds.Length; i++)
        {
            if (_kinds[i] is ScrewOverlayKind.Pass or ScrewOverlayKind.Fail)
            {
                continue;
            }

            _kinds[i] = i + 1 == _current ? ScrewOverlayKind.Current : ScrewOverlayKind.Pending;
        }
    }

    private void Reset()
    {
        Array.Fill(_kinds, ScrewOverlayKind.Pending);
        _current = 0;
        _latched = false;
        _baseline = null;
    }

    private static ScrewOverlayKind[] CreatePending()
    {
        var kinds = new ScrewOverlayKind[ScrewOverlayLayout.Count];
        Array.Fill(kinds, ScrewOverlayKind.Pending);
        return kinds;
    }

    private static (double Torque, double Angle, double Depth)? TrySample(TighteningSnapshot tightening)
    {
        if (!IsPresent(tightening.TorqueNm)
            || !IsPresent(tightening.AngleDeg)
            || !IsPresent(tightening.DepthMm))
        {
            return null;
        }

        return (tightening.TorqueNm.Value, tightening.AngleDeg.Value, tightening.DepthMm.Value);
    }

    private static bool IsPresent(TimedValue<double> value) =>
        value.LastValidUtc is not null && value.Freshness != Freshness.Unavailable;
}
