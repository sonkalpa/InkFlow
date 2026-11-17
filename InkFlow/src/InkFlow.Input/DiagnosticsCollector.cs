using System.Collections.Concurrent;
using InkFlow.Input;

namespace InkFlow.Input;

/// <summary>
/// Passive observer of the packet stream for the diagnostics panel.
/// Subscribes to Down/Move/Up; computes live report rate (Hz) and pressure history.
/// Never touches the rendering path.
/// </summary>
public sealed class DiagnosticsCollector : IDisposable
{
    private readonly ConcurrentQueue<long> _recent = new();   // timestamps of recent packets
    private readonly ConcurrentQueue<double> _pressure = new();
    private long _packetCount;

    public event Action? Updated;

    public long PacketCount => Interlocked.Read(ref _packetCount);
    public double LastPressure { get; private set; }
    public double ReportHz { get; private set; }
    public PointerKind LastSource { get; private set; }

    /// <summary>Snapshot of the last ~128 pressure samples (0..1), oldest first.</summary>
    public double[] PressureSnapshot()
    {
        lock (_pressure) return _pressure.ToArray();
    }

    public void Observe(Action<InkPacket> hook, StylusInputSource src)
    {
        src.Down += hook;
        src.Move += hook;
        src.Up += hook;
    }

    public void HandlePacket(InkPacket p)
    {
        Interlocked.Increment(ref _packetCount);
        LastPressure = p.RawPressure;
        LastSource = p.Source;

        long now = p.TimestampUs;
        _recent.Enqueue(now);
        while (_recent.Count > 64) _recent.TryDequeue(out _);

        lock (_pressure)
        {
            _pressure.Enqueue(p.RawPressure);
            while (_pressure.Count > 128) _pressure.TryDequeue(out _);
        }

        // Median interval → robust Hz
        long[] ts = _recent.ToArray();
        if (ts.Length >= 8)
        {
            var gaps = new long[ts.Length - 1];
            for (int i = 1; i < ts.Length; i++) gaps[i - 1] = ts[i] - ts[i - 1];
            Array.Sort(gaps);
            double medianUs = gaps[gaps.Length / 2];
            if (medianUs > 0) ReportHz = Math.Min(2000, 1_000_000 / medianUs);
        }
        Updated?.Invoke();
    }

    public void Dispose() { }
}
