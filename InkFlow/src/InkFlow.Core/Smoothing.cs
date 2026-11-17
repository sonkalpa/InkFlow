namespace InkFlow.Core;

/// <summary>Exponential stroke stabilization: tames hand jitter with minimal lag.</summary>
public sealed class ExponentialStabilizer
{
    private Point2 _filtered;
    private bool _started;

    /// <summary>0 = raw, 1 = frozen. Typical 0.45.</summary>
    public double Strength { get; set; }

    public void Reset() => _started = false;

    public Point2 Filter(Point2 raw)
    {
        if (!_started) { _filtered = raw; _started = true; return _filtered; }
        double k = Math.Clamp(1.0 - Strength, 0.05, 1.0);   // fraction of the gap closed per sample
        // Catch-up on large jumps (fast motion, sparse mouse packets): otherwise the
        // filtered point trails far behind the pen and the stroke visibly ends short.
        double dx = raw.X - _filtered.X, dy = raw.Y - _filtered.Y;
        double d = Math.Sqrt(dx * dx + dy * dy);
        if (d > 8) k = Math.Max(k, Math.Min(1.0, d / 60.0));
        _filtered = new Point2(_filtered.X + dx * k, _filtered.Y + dy * k);
        return _filtered;
    }
}

public static class CatmullRom
{
    /// <summary>
    /// Samples a Catmull-Rom spline through the points; pressures are linearly
    /// interpolated to match the samples. Use the pressures for stroke widths.
    /// </summary>
    public static (List<Point2> Points, double[] Pressures) Sample(IReadOnlyList<StrokePoint> pts, int samplesPerSegment = 4)
    {
        int n = pts.Count;
        if (n <= 2)
        {
            var exact = new List<Point2>(n);
            var pr = new double[n];
            for (int i = 0; i < n; i++)
            {
                exact.Add(new Point2(pts[i].X, pts[i].Y));
                pr[i] = pts[i].Pressure;
            }
            return (exact, pr);
        }

        var outPts = new List<Point2>(n * samplesPerSegment);
        var outPr = new double[n * samplesPerSegment];
        int count = 0;
        for (int i = 0; i < n - 1; i++)
        {
            var p0 = new Point2(pts[Math.Max(i - 1, 0)].X, pts[Math.Max(i - 1, 0)].Y);
            var p1 = new Point2(pts[i].X, pts[i].Y);
            var p2 = new Point2(pts[i + 1].X, pts[i + 1].Y);
            var p3 = new Point2(pts[Math.Min(i + 2, n - 1)].X, pts[Math.Min(i + 2, n - 1)].Y);
            double pr1 = pts[i].Pressure, pr2 = pts[i + 1].Pressure;

            // t=0 .. t<1 per segment; the junction point (t=1) arrives as the next segment's t=0
            for (int s = 0; s < samplesPerSegment; s++)
            {
                double t = s / (double)samplesPerSegment;
                outPts.Add(Eval(p0, p1, p2, p3, t));
                outPr[count++] = pr1 + (pr2 - pr1) * t;
            }
        }
        outPts.Add(new Point2(pts[n - 1].X, pts[n - 1].Y));
        Array.Resize(ref outPr, outPts.Count);
        outPr[^1] = pts[n - 1].Pressure;
        return (outPts, outPr);
    }

    private static Point2 Eval(Point2 p0, Point2 p1, Point2 p2, Point2 p3, double t)
    {
        double t2 = t * t, t3 = t2 * t;
        double x = 0.5 * ((2 * p1.X) + (-p0.X + p2.X) * t
                          + (2 * p0.X - 5 * p1.X + 4 * p2.X - p3.X) * t2
                          + (-p0.X + 3 * p1.X - 3 * p2.X + p3.X) * t3);
        double y = 0.5 * ((2 * p1.Y) + (-p0.Y + p2.Y) * t
                          + (2 * p0.Y - 5 * p1.Y + 4 * p2.Y - p3.Y) * t2
                          + (-p0.Y + 3 * p1.Y - 3 * p2.Y + p3.Y) * t3);
        return new Point2(x, y);
    }
}
