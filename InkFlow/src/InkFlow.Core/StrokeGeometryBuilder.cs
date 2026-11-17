namespace InkFlow.Core;

/// <summary>
/// Converts a pressure-varying centerline into a closed outline polygon:
/// tangent quads between per-point discs + round caps. Pressure ⇒ width.
/// </summary>
public static class StrokeGeometryBuilder
{
    /// <summary>
    /// Builds the closed outline polygon for a sampled centerline.
    /// </summary>
    /// <param name="centerline">sampled centerline points</param>
    /// <param name="halfWidths">half-width (DIU) for each centerline point (same count)</param>
    /// <returns>Polygon vertices: left side forward → end cap → right side backward → start cap.</returns>
    public static List<Point2> BuildOutline(List<Point2> centerline, IReadOnlyList<double> halfWidths)
    {
        var result = new List<Point2>(centerline.Count * 2 + 24);
        int n = centerline.Count;
        if (n == 0) return result;
        if (n == 1) { AddDot(result, centerline[0], halfWidths[0]); return result; }

        var left = new Point2[n];
        var right = new Point2[n];

        for (int i = 0; i < n; i++)
        {
            var nrm = NormalAt(centerline, i, n);
            double w = Math.Max(0.35, halfWidths[i]);
            left[i] = new Point2(centerline[i].X + nrm.X * w, centerline[i].Y + nrm.Y * w);
            right[i] = new Point2(centerline[i].X - nrm.X * w, centerline[i].Y - nrm.Y * w);
        }

        // left side forward (includes left[0] .. left[n-1])
        for (int i = 0; i < n; i++) result.Add(left[i]);

        // end cap: left[n-1] → right[n-1], bulging along +tangent
        AddCap(result, centerline[n - 1], left[n - 1], right[n - 1],
               new Point2(centerline[n - 1].X - centerline[n - 2].X,
                          centerline[n - 1].Y - centerline[n - 2].Y),
               halfWidths[n - 1]);

        // right side backward: right[n-2] .. right[1]
        for (int i = n - 2; i >= 1; i--) result.Add(right[i]);

        // start cap: right[1-ish] → left[0], bulging along −tangent
        AddCap(result, centerline[0], right[0], left[0],
               new Point2(centerline[0].X - centerline[1].X,
                          centerline[0].Y - centerline[1].Y),
               halfWidths[0]);

        return result;
    }

    private static Point2 NormalAt(List<Point2> pts, int i, int n)
    {
        Point2 prev = pts[Math.Max(i - 1, 0)], next = pts[Math.Min(i + 1, n - 1)];
        double tx = next.X - prev.X, ty = next.Y - prev.Y;
        double len = Math.Sqrt(tx * tx + ty * ty);
        if (len < 1e-9) return new Point2(0, -1);
        return new Point2(ty / len, -tx / len);
    }

    /// <summary>Semicircular cap from 'from' to 'to' around 'center', bulging toward 'throughDir'.</summary>
    private static void AddCap(List<Point2> result, Point2 center, Point2 from, Point2 to, Point2 throughDir, double radius)
    {
        if (radius <= 0.35) { result.Add(to); return; }
        double a0 = Math.Atan2(from.Y - center.Y, from.X - center.X);
        double a1 = Math.Atan2(to.Y - center.Y, to.X - center.X);
        double aThrough = Math.Atan2(throughDir.Y, throughDir.X);

        double da = NormalizeAngle(a1 - a0);           // (−π, +π]
        double dThrough = NormalizeAngle(aThrough - a0);
        if (da >= 0)
        {
            if (dThrough < 0) da -= 2 * Math.PI;       // sweep the long way through aThrough
        }
        else if (dThrough > 0) da += 2 * Math.PI;

        const int Steps = 6;
        for (int s = 1; s <= Steps; s++)
        {
            double a = a0 + da * s / Steps;
            result.Add(new Point2(center.X + Math.Cos(a) * radius, center.Y + Math.Sin(a) * radius));
        }
    }

    private static void AddDot(List<Point2> result, Point2 c, double halfWidth)
    {
        double r = Math.Max(0.35, halfWidth);
        for (int s = 0; s < 12; s++)
        {
            double a = 2 * Math.PI * s / 12;
            result.Add(new Point2(c.X + Math.Cos(a) * r, c.Y + Math.Sin(a) * r));
        }
    }

    private static double NormalizeAngle(double a)
    {
        while (a > Math.PI) a -= 2 * Math.PI;
        while (a < -Math.PI) a += 2 * Math.PI;
        return a;
    }
}
