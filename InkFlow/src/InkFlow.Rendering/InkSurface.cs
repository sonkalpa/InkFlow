using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using InkFlow.Core;
using InkFlow.Input;

namespace InkFlow.Rendering;

/// <summary>Tool the surface currently uses for input gestures.</summary>
public enum ToolMode : byte { Draw = 0, EraseStroke = 1, ErasePixel = 2 }

/// <summary>
/// The writing surface. Owns the committed-stroke cache bitmap, the live stroke overlay,
/// the vector stroke list, and the undo stack. All ink state lives here.
/// </summary>
public sealed class InkSurface : FrameworkElement
{
    private readonly DrawingVisual _bgVisual = new();
    private readonly DrawingVisual _cacheVisual = new();
    private readonly DrawingVisual _liveVisual = new();
    private readonly UndoStack _undo = new();

    private readonly List<Stroke> _strokes = new();
    private readonly ExponentialStabilizer _stabilizer = new();

    private WriteableBitmap? _cache;
    private double _pdip = 1.0;                 // device pixels per DIU
    private Size _pageSize;                     // DIU

    private ActiveBrush _brush = new();
    private InputSettings _settings = new();
    private ToolMode _tool = ToolMode.Draw;
    public double EraserSize { get; set; } = 14;   // DIU radius

    private List<StrokePoint> _activePts = new();
    private bool _strokeOpen;
    private ulong _nextStrokeId = 1;
    private Point2 _lastLivePos;
    private bool _hasLastLive;

    // Erase-session state
    private readonly List<Stroke> _sessionRemoved = new();
    private readonly List<(Stroke Original, List<Stroke> Pieces)> _sessionSplits = new();
    private Point2 _lastErasePos;
    private bool _eraseSessionOpen;

    public InkSurface()
    {
        AddVisualChild(_bgVisual);
        AddVisualChild(_cacheVisual);
        AddVisualChild(_liveVisual);
        Loaded += (_, _) => EnsureBitmap();
        SizeChanged += (_, _) => OnSizeChanged();
    }

    /// <summary>On resize: recreate the page bitmap and re-bake all strokes, deferred to Background priority.</summary>
    private void OnSizeChanged()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        _needsFullRebake = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (!_needsFullRebake) return;
            _needsFullRebake = false;
            EnsureBitmap();
            RebakeRegion(new Box(0, 0, _pageSize.Width, _pageSize.Height));
        });
    }

    private bool _needsFullRebake;

    public UndoStack Undo => _undo;

    public void SetBrush(ActiveBrush brush) { _brush = brush; if (_tool != ToolMode.Draw) SetTool(ToolMode.Draw); }
    public void SetSettings(InputSettings settings) => _settings = settings;
    public void SetTool(ToolMode tool) => _tool = tool;
    public ToolMode Tool => _tool;
    public IReadOnlyList<Stroke> Strokes => _strokes;

    // ---------------- input plumbing (called by App) ----------------

    public void OnDown(InkPacket p)
    {
        if (EnsureBitmap())
            RebakeRegion(new Box(0, 0, _pageSize.Width, _pageSize.Height));
        if (_tool == ToolMode.Draw) BeginStroke(p);
        else BeginErase(p);
    }

    public void OnMove(InkPacket p)
    {
        if (_strokeOpen) ExtendStroke(p);
        else if (_eraseSessionOpen) ExtendErase(p);
    }

    public void OnUp(InkPacket p)
    {
        if (_strokeOpen) FinishStroke(p);
        else if (_eraseSessionOpen) FinishErase(p);
    }

    // ---------------- drawing a stroke ----------------

    private void BeginStroke(InkPacket p)
    {
        _stabilizer.Reset();
        _stabilizer.Strength = _settings.StabilizerStrength;
        _activePts.Clear();
        _strokeOpen = true;
        _hasLastLive = false;
        ExtendStroke(p);
    }

    private void ExtendStroke(InkPacket p)
    {
        double pressure = PressureCurve.Apply(p.RawPressure, _settings);
        Point2 raw = new(p.X, p.Y);
        Point2 s = _stabilizer.Filter(raw);
        _activePts.Add(new StrokePoint(s.X, s.Y, pressure, p.TimestampUs));
        RenderLiveStroke();
    }

    private void FinishStroke(InkPacket p)
    {
        _strokeOpen = false;

        // degenerate strokes: a quick tap is a dot; nothing at all → discard
        if (_activePts.Count == 0) return;

        var stroke = _brush.ToStroke(new List<StrokePoint>(_activePts));
        stroke.Id = _nextStrokeId++;
        if (stroke.Points.Count == 1)
        {
            // make taps visible as dots (width ≥ brush width)
            stroke.Points[0] = stroke.Points[0] with { Pressure = 0.6 };
        }

        _undo.Push(new AddStrokeCommand(this, stroke));
        RenderLiveStroke(); // clears the live layer (no open stroke)
        DebugLogCommit(stroke);
    }

    /// <summary>Set INKFLOW_DEBUG=1 to log every commit (region size, baked ink pixels) to %TEMP%.</summary>
    private void DebugLogCommit(Stroke stroke)
    {
        if (Environment.GetEnvironmentVariable("INKFLOW_DEBUG") != "1") return;
        try
        {
            int ink = CountInkPixels(stroke.Bounds);
            File.AppendAllText(
                Path.Combine(Path.GetTempPath(), "inkflow-debug.log"),
                $"{DateTime.Now:HH:mm:ss.fff} commit id={stroke.Id} pts={stroke.Points.Count} " +
                $"bounds=({stroke.Bounds.X0:F0},{stroke.Bounds.Y0:F0})-({stroke.Bounds.X1:F0},{stroke.Bounds.Y1:F0}) " +
                $"inkPixels={ink}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void RenderLiveStroke()
    {
        using var ctx = _liveVisual.RenderOpen();

        if (!_strokeOpen || _activePts.Count == 0) return;

        // Sub-pixel skip: at high report rates many packets move < 1px.
        var lastPt = _activePts[^1];
        var lastPos = new Point2(lastPt.X, lastPt.Y);
        if (_hasLastLive && lastPos.DistanceTo(_lastLivePos) < 0.5) return;
        _lastLivePos = lastPos;
        _hasLastLive = true;

        // Cap per-packet cost: decimate long strokes and lower sampling density,
        // so geometry rebuild stays O(1)-ish no matter how long the stroke grows.
        var src = DecimateForLive(_activePts, 512);
        var (center, pressures) = CatmullRom.Sample(src, SampleDensity(src.Count));
        var half = new double[center.Count];
        for (int i = 0; i < center.Count; i++)
            half[i] = BrushWidth.For(_brush.Kind, _brush.Thickness, pressures[i]) / 2;

        var outline = StrokeGeometryBuilder.BuildOutline(center, half);
        if (outline.Count < 3) return;

        ctx.DrawGeometry(LiveBrush(), null, GeometryFromOutline(outline));
    }

    private static int SampleDensity(int n) => n < 200 ? 4 : n < 800 ? 2 : 1;

    /// <summary>Keeps at most 'max' points (always including the newest), for live rendering.</summary>
    private static List<StrokePoint> DecimateForLive(List<StrokePoint> pts, int max)
    {
        if (pts.Count <= max) return pts;
        int stride = (pts.Count + max - 1) / max;
        var decimated = new List<StrokePoint>(max + 2);
        for (int i = 0; i < pts.Count; i += stride) decimated.Add(pts[i]);
        if (decimated[^1].TimestampUs != pts[^1].TimestampUs) decimated.Add(pts[^1]);
        return decimated;
    }

    private static Geometry GeometryFromOutline(List<Point2> outline)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(outline[0].X, outline[0].Y), true, true);
            for (int i = 1; i < outline.Count; i++)
                g.LineTo(new Point(outline[i].X, outline[i].Y), true, false);
        }
        geo.Freeze();
        return geo;
    }

    private Brush LiveBrush()
    {
        var c = _brush.Color;
        byte a = (byte)(c.A * _brush.Opacity);
        var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    // ---------------- erasing ----------------

    private void BeginErase(InkPacket p) { _eraseSessionOpen = true; _lastErasePos = new Point2(p.X, p.Y); ExtendErase(p); }

    private void ExtendErase(InkPacket p)
    {
        var pos = new Point2(p.X, p.Y);
        double r = EraserSize;
        double step = Math.Max(2, r / 2);
        double d = pos.DistanceTo(_lastErasePos);
        int steps = Math.Max(1, (int)(d / step));
        for (int s = 1; s <= steps; s++)
        {
            double t = s / (double)steps;
            var mid = new Point2(_lastErasePos.X + (pos.X - _lastErasePos.X) * t,
                                 _lastErasePos.Y + (pos.Y - _lastErasePos.Y) * t);
            EraseAt(mid, r);
        }
        _lastErasePos = pos;
    }

    private void FinishErase(InkPacket p)
    {
        _eraseSessionOpen = false;
        if (_sessionRemoved.Count > 0)
        {
            _undo.Push(new EraseSessionCommand(this, _sessionRemoved.ToArray(), null));
            _sessionRemoved.Clear();
        }
        if (_sessionSplits.Count > 0)
        {
            _undo.Push(new EraseSessionCommand(this, null, _sessionSplits.ToArray()));
            _sessionSplits.Clear();
        }
    }

    private void EraseAt(Point2 pos, double radius)
    {
        if (_tool == ToolMode.EraseStroke)
        {
            for (int i = _strokes.Count - 1; i >= 0; i--)
            {
                var st = _strokes[i];
                if (!st.Bounds.Intersects(MakeBox(pos, radius + st.BaseWidth))) continue;
                if (StrokeHitsPoint(st, pos, radius + st.BaseWidth / 2))
                {
                    _strokes.RemoveAt(i);
                    _sessionRemoved.Add(st);
                    RebakeRegion(st.Bounds);
                }
            }
        }
        else // ErasePixel
        {
            for (int i = _strokes.Count - 1; i >= 0; i--)
            {
                var st = _strokes[i];
                if (!st.Bounds.Intersects(MakeBox(pos, radius))) continue;
                var pieces = SplitStroke(st, pos, radius);
                if (pieces.Count == 0)
                {
                    _strokes.RemoveAt(i);
                    _sessionRemoved.Add(st);
                    RebakeRegion(st.Bounds);
                }
                else if (pieces.Count == 1 && SameLength(pieces[0], st))
                {
                    // untouched
                }
                else
                {
                    _strokes.RemoveAt(i);
                    foreach (var piece in pieces) piece.Id = _nextStrokeId++;
                    _strokes.AddRange(pieces);
                    _sessionSplits.Add((st, pieces));
                    RebakeRegion(st.Bounds);
                }
            }
        }
    }

    private static bool SameLength(Stroke a, Stroke b) => a.Points.Count == b.Points.Count;

    private static Box MakeBox(Point2 p, double r) => new(p.X - r, p.Y - r, p.X + r, p.Y + r);

    private static bool StrokeHitsPoint(Stroke st, Point2 p, double r)
    {
        double r2 = r * r;
        foreach (var q in st.Points)
        {
            double dx = q.X - p.X, dy = q.Y - p.Y;
            if (dx * dx + dy * dy <= r2) return true;
        }
        return false;
    }

    /// <summary>Splits a stroke at points within 'radius' of the eraser position.</summary>
    private static List<Stroke> SplitStroke(Stroke st, Point2 pos, double radius)
    {
        var pieces = new List<Stroke>();
        var run = new List<StrokePoint>();
        double r2 = radius * radius;
        foreach (var q in st.Points)
        {
            double dx = q.X - pos.X, dy = q.Y - pos.Y;
            bool hit = dx * dx + dy * dy <= r2;
            if (hit)
            {
                if (run.Count >= 2) pieces.Add(MakePiece(st, run));
                run = new List<StrokePoint>();
            }
            else run.Add(q);
        }
        if (run.Count >= 2) pieces.Add(MakePiece(st, run));
        return pieces;
    }

    private static Stroke MakePiece(Stroke src, List<StrokePoint> pts)
    {
        var piece = new Stroke
        {
            Id = 0,
            Brush = src.Brush,
            Color = src.Color,
            BaseWidth = src.BaseWidth,
            Opacity = src.Opacity,
            Points = pts,
        };
        piece.RecomputeBounds(src.BaseWidth * 1.5 + 4);
        return piece;
    }

    // ---------------- commands ----------------

    private sealed class AddStrokeCommand : IInkCommand
    {
        private readonly InkSurface _s;
        private readonly Stroke _stroke;
        public AddStrokeCommand(InkSurface s, Stroke stroke) { _s = s; _stroke = stroke; }
        public string Description => "Add stroke";
        public void Do()
        {
            if (_stroke.Id == 0) _stroke.Id = _s._nextStrokeId++;
            if (_stroke.Id >= _s._nextStrokeId) _s._nextStrokeId = _stroke.Id + 1;
            _s._strokes.Add(_stroke);
            _s.RebakeRegion(_stroke.Bounds);
        }
        public void Undo()
        {
            _s._strokes.Remove(_stroke);
            _s.RebakeRegion(_stroke.Bounds);
        }
    }

    private sealed class EraseSessionCommand : IInkCommand
    {
        private readonly InkSurface _s;
        private readonly Stroke[]? _removed;
        private readonly (Stroke, List<Stroke>)[]? _splits;
        private bool _appliedDuringSession;

        public EraseSessionCommand(InkSurface s, Stroke[]? removed, (Stroke, List<Stroke>)[]? splits)
        {
            _s = s; _removed = removed; _splits = splits;
            _appliedDuringSession = true; // erase effects were applied live as the user swiped
        }

        public string Description => "Erase";

        public void Do()
        {
            if (!_appliedDuringSession)
            {
                if (_removed != null) { foreach (var st in _removed) _s._strokes.Remove(st); }
                if (_splits != null)
                {
                    foreach (var (orig, pieces) in _splits)
                    {
                        _s._strokes.Remove(orig);
                        _s._strokes.AddRange(pieces);
                    }
                }
                RebakeAll();
            }
            _appliedDuringSession = false; // next Do() (redo) must re-apply
        }

        public void Undo()
        {
            if (_removed != null) { foreach (var st in _removed) _s._strokes.Add(st); }
            if (_splits != null)
            {
                // reverse order: later splits must be undone first (pieces of pieces)
                for (int i = _splits.Length - 1; i >= 0; i--)
                {
                    var (orig, pieces) = _splits[i];
                    foreach (var p in pieces) _s._strokes.Remove(p);
                    _s._strokes.Add(orig);
                }
            }
            RebakeAll();
        }

        private void RebakeAll()
        {
            Box u = Box.Empty;
            if (_removed != null) foreach (var st in _removed) u = Box.Union(u, st.Bounds);
            if (_splits != null) foreach (var (orig, _) in _splits) u = Box.Union(u, orig.Bounds);
            if (!u.IsEmpty) _s.RebakeRegion(u);
        }
    }

    // ---------------- page-level operations ----------------

    public void ClearPage()
    {
        if (_strokes.Count == 0) return;
        _undo.Push(new ClearPageCommand(this));
    }

    private sealed class ClearPageCommand : IInkCommand
    {
        private readonly InkSurface _s;
        private List<Stroke>? _saved;
        public ClearPageCommand(InkSurface s) { _s = s; }
        public string Description => "Clear page";
        public void Do()
        {
            _saved = new List<Stroke>(_s._strokes);
            _s._strokes.Clear();
            _s.RebakeRegion(new Box(0, 0, _s._pageSize.Width, _s._pageSize.Height));
        }
        public void Undo()
        {
            if (_saved == null) return;
            _s._strokes.AddRange(_saved);
            _s.RebakeRegion(new Box(0, 0, _s._pageSize.Width, _s._pageSize.Height));
        }
    }

    public byte[] SerializeStrokes() => InkFlow.Core.Serialization.StrokeCodec.Encode(_strokes);

    public void LoadStrokes(byte[] data)
    {
        EnsureBitmap();
        var loaded = InkFlow.Core.Serialization.StrokeCodec.Decode(data);
        _strokes.Clear();
        foreach (var s in loaded) _strokes.Add(s);
        foreach (var s in _strokes) if (s.Id >= _nextStrokeId) _nextStrokeId = s.Id + 1;
        RebakeRegion(new Box(0, 0, _pageSize.Width, _pageSize.Height));
    }

    // ---------------- bitmap cache ----------------

    private bool EnsureBitmap()
    {
        double w = ActualWidth <= 0 ? 1200 : ActualWidth;
        double h = ActualHeight <= 0 ? 800 : ActualHeight;
        if (_cache != null && _pageSize.Width == w && _pageSize.Height == h) return false;

        _pdip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (_pdip <= 0) _pdip = 1.0;
        _pageSize = new Size(w, h);

        int pxW = Math.Max(1, (int)Math.Ceiling(w * _pdip));
        int pxH = Math.Max(1, (int)Math.Ceiling(h * _pdip));
        _cache = new WriteableBitmap(pxW, pxH, 96 * _pdip, 96 * _pdip, PixelFormats.Pbgra32, null);

        using (var c = _cacheVisual.RenderOpen())
            c.DrawImage(_cache, new Rect(0, 0, w, h));

        using (var b = _bgVisual.RenderOpen())
            b.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));

        return true; // bitmap was (re)created — caller must re-bake content
    }

    /// <summary>
    /// Re-renders a rectangular region of the page into the cache bitmap:
    /// clears the region, then composites every stroke intersecting it.
    /// This is the single write path for the committed cache.
    /// </summary>
    private void RebakeRegion(Box region)
    {
        if (region.IsEmpty) return;

        // If the bitmap was just (re)created, nothing is drawn yet — re-bake the whole page.
        if (EnsureBitmap())
            region = new Box(0, 0, _pageSize.Width, _pageSize.Height);
        if (_cache == null) return;

        double pageW = _pageSize.Width, pageH = _pageSize.Height;
        region = new Box(
            Math.Max(0, region.X0), Math.Max(0, region.Y0),
            Math.Min(pageW, region.X1), Math.Min(pageH, region.Y1));
        if (region.Width <= 0 || region.Height <= 0) return;

        int rx = (int)Math.Floor(region.X0 * _pdip);
        int ry = (int)Math.Floor(region.Y0 * _pdip);
        int rw = Math.Min(_cache.PixelWidth - rx, (int)Math.Ceiling(region.Width * _pdip) + 1);
        int rh = Math.Min(_cache.PixelHeight - ry, (int)Math.Ceiling(region.Height * _pdip) + 1);
        if (rw <= 0 || rh <= 0) return;

        // 1. clear region
        var blank = new byte[rw * rh * 4];
        _cache.WritePixels(new Int32Rect(rx, ry, rw, rh), blank, rw * 4, 0);

        // 2. composite every stroke intersecting the region, clipped to it
        var clip = new RectangleGeometry(new Rect(region.X0, region.Y0, region.Width, region.Height));
        var translate = new TranslateTransform(-region.X0, -region.Y0);
        clip.Freeze(); translate.Freeze();

        var target = new DrawingVisual();
        using (var ctx = target.RenderOpen())
        {
            ctx.PushClip(clip);
            ctx.PushTransform(translate);
            foreach (var s in _strokes)
            {
                if (!s.Bounds.Intersects(region)) continue;
                ctx.DrawGeometry(StrokeBrush(s), null, BuildStrokeGeometry(s));
            }
            ctx.Pop(); ctx.Pop();
        }

        var rtb = new RenderTargetBitmap(rw, rh, 96 * _pdip, 96 * _pdip, PixelFormats.Pbgra32);
        rtb.Render(target);

        var pixels = new byte[rw * rh * 4];
        rtb.CopyPixels(pixels, rw * 4, 0);

        // 3. blend onto the cache (region was cleared, but surrounding antialiased
        //    edges of neighbouring strokes must stay intact → true over-composition)
        _cache.WritePixels(new Int32Rect(rx, ry, rw, rh), pixels, rw * 4, 0);
    }

    private static Brush StrokeBrush(Stroke s)
    {
        byte a = (byte)(s.Color.A * s.Opacity);
        var b = new SolidColorBrush(Color.FromArgb(a, s.Color.R, s.Color.G, s.Color.B));
        b.Freeze();
        return b;
    }

    private static Geometry BuildStrokeGeometry(Stroke s)
    {
        // committed bakes happen once per stroke — full density, but decimate
        // extreme-length strokes to keep the single bake bounded
        var src = s.Points.Count > 4096 ? DecimateForLive(s.Points, 4096) : s.Points;
        var (center, pressures) = CatmullRom.Sample(src, 4);
        var half = new double[center.Count];
        for (int i = 0; i < center.Count; i++)
            half[i] = BrushWidth.For(s.Brush, s.BaseWidth, pressures[i]) / 2;
        var outline = StrokeGeometryBuilder.BuildOutline(center, half);
        if (outline.Count < 3) return Geometry.Empty;
        return GeometryFromOutline(outline);
    }

    // ---------------- visual plumbing ----------------

    protected override int VisualChildrenCount => 3;
    protected override Visual GetVisualChild(int index) => index switch
    {
        0 => _bgVisual, 1 => _cacheVisual, _ => _liveVisual,
    };

    /// <summary>Test/diagnostic hook: counts non-transparent pixels in a region of the page cache.</summary>
    internal int CountInkPixels(Box region)
    {
        if (_cache == null) return -1;
        int rx = (int)Math.Floor(region.X0 * _pdip);
        int ry = (int)Math.Floor(region.Y0 * _pdip);
        int rw = Math.Min(_cache.PixelWidth - rx, (int)Math.Ceiling(region.Width * _pdip));
        int rh = Math.Min(_cache.PixelHeight - ry, (int)Math.Ceiling(region.Height * _pdip));
        if (rw <= 0 || rh <= 0) return -1;
        var px = new byte[rw * rh * 4];
        _cache.CopyPixels(new Int32Rect(rx, ry, rw, rh), px, rw * 4, 0);
        int count = 0;
        for (int i = 3; i < px.Length; i += 4) if (px[i] > 0) count++;
        return count;
    }
}
