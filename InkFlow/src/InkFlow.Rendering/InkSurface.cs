using System.IO;
using System.Windows;
using System.Windows.Media;
using InkFlow.Core;
using InkFlow.Documents;
using InkFlow.Input;

namespace InkFlow.Rendering;

/// <summary>Tool the surface currently uses for input gestures.</summary>
public enum ToolMode : byte { Draw = 0, EraseStroke = 1, ErasePixel = 2 }

/// <summary>
/// Container of stroke visuals. Uses an explicit VisualCollection — the canonical
/// WPF pattern — so children are reliably registered and rendered.
/// </summary>
public sealed class VisualLayer : FrameworkElement
{
    private readonly VisualCollection _children;

    public VisualLayer() => _children = new VisualCollection(this);

    protected override int VisualChildrenCount => _children.Count;
    protected override Visual GetVisualChild(int index) => _children[index];

    public void Add(DrawingVisual child) => _children.Add(child);
    public void Remove(DrawingVisual child) => _children.Remove(child);
    public int Count => _children.Count;
    public void RemoveAll() => _children.Clear();
}

/// <summary>
/// The writing surface. Every committed stroke is a retained DrawingVisual
/// (the same rendering path as the live overlay — proven reliable), so committing
/// is O(1) and there is no bitmap re-bake step that can silently fail.
/// Vector strokes are always retained; undo/redo just adds/removes visuals.
/// </summary>
public sealed class InkSurface : FrameworkElement
{
    private readonly DrawingVisual _bgLayer = new();
    private readonly VisualLayer _strokeLayer = new();
    private readonly DrawingVisual _liveVisual = new();
    private readonly UndoStack _undo = new();
    private readonly Dictionary<Stroke, DrawingVisual> _visuals = new();

    private readonly List<Stroke> _strokes = new();
    private readonly ExponentialStabilizer _stabilizer = new();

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
        AddVisualChild(_bgLayer);
        AddVisualChild(_strokeLayer);
        AddVisualChild(_liveVisual);
        DrawBackground();
        Loaded += (_, _) => DrawBackground();
        SizeChanged += (_, _) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,
            new Action(DrawBackground));
    }

    public UndoStack Undo => _undo;

    public void SetBrush(ActiveBrush brush) { _brush = brush; if (_tool != ToolMode.Draw) SetTool(ToolMode.Draw); }
    public void SetSettings(InputSettings settings) => _settings = settings;
    public void SetTool(ToolMode tool) => _tool = tool;
    public ToolMode Tool => _tool;
    public IReadOnlyList<Stroke> Strokes => _strokes;
    internal int StrokeVisualCount => _strokeLayer.Count;

    // Page template + background (Phase 2)
    public PageTemplate Template { get; set; } = PageTemplate.Blank;
    public RgbaColor PageBackground { get; set; } = new(255, 255, 254, 255);

    public void SetTemplate(PageTemplate template) { Template = template; DrawBackground(); }
    public void SetPageBackground(RgbaColor color) { PageBackground = color; DrawBackground(); }

    private void DrawBackground()
    {
        double w = Width is > 0 and var fw && !double.IsNaN(fw) ? fw : ActualWidth <= 0 ? 1200 : ActualWidth;
        double h = Height is > 0 and var fh && !double.IsNaN(fh) ? fh : ActualHeight <= 0 ? 800 : ActualHeight;
        using var ctx = _bgLayer.RenderOpen();

        var bg = new SolidColorBrush(Color.FromArgb(PageBackground.A, PageBackground.R, PageBackground.G, PageBackground.B));
        bg.Freeze();
        ctx.DrawRectangle(bg, null, new Rect(0, 0, w, h));

        var lineBrush = new SolidColorBrush(Color.FromArgb(60, 120, 120, 140));
        lineBrush.Freeze();
        var dotBrush = new SolidColorBrush(Color.FromArgb(90, 120, 120, 140));
        dotBrush.Freeze();

        switch (Template)
        {
            case PageTemplate.Ruled:
            case PageTemplate.CollegeRuled:
            {
                double spacing = Template == PageTemplate.CollegeRuled ? 24 : 32;
                var pen = new Pen(lineBrush, 1);
                for (double y = spacing; y < h; y += spacing)
                    ctx.DrawLine(pen, new Point(0, y), new Point(w, y));
                break;
            }
            case PageTemplate.Graph:
            {
                double spacing = 24;
                var pen = new Pen(lineBrush, 1);
                for (double x = spacing; x < w; x += spacing)
                    ctx.DrawLine(pen, new Point(x, 0), new Point(x, h));
                for (double y = spacing; y < h; y += spacing)
                    ctx.DrawLine(pen, new Point(0, y), new Point(w, y));
                break;
            }
            case PageTemplate.DotGrid:
            {
                double spacing = 24;
                for (double x = spacing; x < w; x += spacing)
                    for (double y = spacing; y < h; y += spacing)
                        ctx.DrawEllipse(dotBrush, null, new Point(x, y), 1.2, 1.2);
                break;
            }
            case PageTemplate.Cornell:
            {
                double spacing = 24;
                var pen = new Pen(lineBrush, 1);
                // header box
                ctx.DrawRectangle(null, pen, new Rect(0, 0, w, 96));
                // cue column
                ctx.DrawLine(new Pen(lineBrush, 1), new Point(w * 0.28, 96), new Point(w * 0.28, h));
                for (double y = 96 + spacing; y < h; y += spacing)
                    ctx.DrawLine(pen, new Point(w * 0.28, y), new Point(w, y));
                break;
            }
            case PageTemplate.Music:
            {
                double spacing = 12;
                var pen = new Pen(lineBrush, 1);
                for (double y = 48; y < h; y += 5 * spacing)
                    for (int i = 0; i < 5; i++)
                        ctx.DrawLine(pen, new Point(0, y + i * spacing), new Point(w, y + i * spacing));
                break;
            }
            case PageTemplate.Planner:
            {
                double spacing = 32;
                var pen = new Pen(lineBrush, 1);
                for (double y = spacing; y < h; y += spacing)
                    ctx.DrawLine(pen, new Point(0, y), new Point(w, y));
                ctx.DrawLine(new Pen(lineBrush, 1), new Point(w / 2, 0), new Point(w / 2, h));
                break;
            }
            // Blank, A4 blank handled by default (no lines)
            default: break;
        }
    }

    // ---------------- input plumbing (called by App) ----------------

    public void OnDown(InkPacket p)
    {
        p = ClampToPage(p);
        if (_tool == ToolMode.Draw) BeginStroke(p);
        else BeginErase(p);
    }

    public void OnMove(InkPacket p)
    {
        p = ClampToPage(p);
        if (_strokeOpen) ExtendStroke(p);
        else if (_eraseSessionOpen) ExtendErase(p);
    }

    public void OnUp(InkPacket p)
    {
        p = ClampToPage(p);
        if (_strokeOpen) FinishStroke(p);
        else if (_eraseSessionOpen) FinishErase(p);
    }

    /// <summary>
    /// A page is a finite sheet: a captured pointer keeps delivering packets
    /// past its edge, and ink must not land where the sheet can never show it.
    /// Before the first layout (zero size, e.g. unit tests) packets pass through.
    /// </summary>
    private InkPacket ClampToPage(InkPacket p)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return p;

        double x = Math.Clamp(p.X, 0, ActualWidth);
        double y = Math.Clamp(p.Y, 0, ActualHeight);
        return x == p.X && y == p.Y ? p : p with { X = x, Y = y };
    }

    // ---------------- stroke attach/detach (single write path) ----------------

    private DrawingVisual CreateStrokeVisual(Stroke s)
    {
        var v = new DrawingVisual();
        using (var ctx = v.RenderOpen())
            ctx.DrawGeometry(StrokeBrush(s), null, BuildStrokeGeometry(s));
        return v;
    }

    internal void AttachStroke(Stroke s)
    {
        _strokes.Add(s);
        var v = CreateStrokeVisual(s);
        _visuals[s] = v;
        _strokeLayer.Add(v);
    }

    internal void DetachStroke(Stroke s)
    {
        _strokes.Remove(s);
        if (_visuals.Remove(s, out var v))
            _strokeLayer.Remove(v);
    }

    private void DetachAllStrokes()
    {
        _strokes.Clear();
        _visuals.Clear();
        _strokeLayer.RemoveAll();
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
        Point2 s = _stabilizer.Filter(new Point2(p.X, p.Y));
        _activePts.Add(new StrokePoint(s.X, s.Y, pressure, p.TimestampUs));
        RenderLiveStroke();
    }

    private void FinishStroke(InkPacket p)
    {
        _strokeOpen = false;

        // Include the exact pen-up position: without this the stroke ends where the
        // last move packet landed (stabilizer lag eats the tail).
        if (_activePts.Count > 0)
        {
            var lastPt = _activePts[^1];
            if (new Point2(lastPt.X, lastPt.Y).DistanceTo(new Point2(p.X, p.Y)) >= 0.5)
                _activePts.Add(new StrokePoint(p.X, p.Y,
                    PressureCurve.Apply(p.RawPressure, _settings), p.TimestampUs));
        }

        if (_activePts.Count == 0) return;

        var stroke = _brush.ToStroke(new List<StrokePoint>(_activePts));
        stroke.Id = _nextStrokeId++;
        if (stroke.Points.Count == 1)
            stroke.Points[0] = stroke.Points[0] with { Pressure = 0.6 };

        _undo.Push(new AddStrokeCommand(this, stroke));
        RenderLiveStroke(); // clears the live layer (no open stroke)
        DebugLogCommit(stroke);
    }

    /// <summary>Set INKFLOW_DEBUG=1 to log every commit to %TEMP%.</summary>
    private void DebugLogCommit(Stroke stroke)
    {
        if (Environment.GetEnvironmentVariable("INKFLOW_DEBUG") != "1") return;
        try
        {
            File.AppendAllText(
                Path.Combine(Path.GetTempPath(), "inkflow-debug.log"),
                $"{DateTime.Now:HH:mm:ss.fff} commit id={stroke.Id} pts={stroke.Points.Count} " +
                $"bounds=({stroke.Bounds.X0:F0},{stroke.Bounds.Y0:F0})-({stroke.Bounds.X1:F0},{stroke.Bounds.Y1:F0}) " +
                $"visuals={_strokeLayer.Count}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void RenderLiveStroke()
    {
        // Order matters: RenderOpen CLEARS the visual's content. Every early
        // return below the open call used to blank the live ink for a frame —
        // at 2000 Hz most packets are sub-pixel, so live ink flickered.
        // Decide whether there is anything to draw BEFORE touching the visual.
        if (!_strokeOpen || _activePts.Count == 0)
        {
            using var clear = _liveVisual.RenderOpen(); // stroke finished → clear live layer
            return;
        }

        // Sub-pixel skip: at high report rates many packets move < 0.5px.
        // Skipping keeps the previous frame's ink on screen.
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
        if (outline.Count < 3) return; // degenerate packet → keep previous ink

        using var ctx = _liveVisual.RenderOpen();
        ctx.DrawGeometry(LiveBrush(), null, GeometryFromOutline(outline));
    }

    private static int SampleDensity(int n) => n < 200 ? 4 : n < 800 ? 2 : 1;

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
        // Nonzero: where the ribbon overlaps itself (retraces, loops, crossings),
        // winding count is ≥ 1 everywhere → ink stays. EvenOdd (the default)
        // punches white holes at every overlap — strokes looked "erased".
        geo.FillRule = FillRule.Nonzero;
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

    private static Brush StrokeBrush(Stroke s)
    {
        byte a = (byte)(s.Color.A * s.Opacity);
        var b = new SolidColorBrush(Color.FromArgb(a, s.Color.R, s.Color.G, s.Color.B));
        b.Freeze();
        return b;
    }

    private static Geometry BuildStrokeGeometry(Stroke s)
    {
        var src = s.Points.Count > 4096 ? DecimateForLive(s.Points, 4096) : s.Points;
        var (center, pressures) = CatmullRom.Sample(src, 4);
        var half = new double[center.Count];
        for (int i = 0; i < center.Count; i++)
            half[i] = BrushWidth.For(s.Brush, s.BaseWidth, pressures[i]) / 2;
        var outline = StrokeGeometryBuilder.BuildOutline(center, half);
        if (outline.Count < 3) return Geometry.Empty;
        return GeometryFromOutline(outline);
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
                    DetachStroke(st);
                    _sessionRemoved.Add(st);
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
                    DetachStroke(st);
                    _sessionRemoved.Add(st);
                }
                else if (pieces.Count == 1 && pieces[0].Points.Count == st.Points.Count)
                {
                    // untouched
                }
                else
                {
                    DetachStroke(st);
                    foreach (var piece in pieces) piece.Id = _nextStrokeId++;
                    foreach (var piece in pieces) AttachStroke(piece);
                    _sessionSplits.Add((st, pieces));
                }
            }
        }
    }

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
            if (!_s._strokes.Contains(_stroke)) _s.AttachStroke(_stroke);
        }
        public void Undo() => _s.DetachStroke(_stroke);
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
                if (_removed != null) foreach (var st in _removed) _s.DetachStroke(st);
                if (_splits != null)
                    foreach (var (orig, pieces) in _splits)
                    {
                        _s.DetachStroke(orig);
                        foreach (var p in pieces) _s.AttachStroke(p);
                    }
            }
            _appliedDuringSession = false; // next Do() (redo) must re-apply
        }

        public void Undo()
        {
            if (_removed != null) foreach (var st in _removed) _s.AttachStroke(st);
            if (_splits != null)
            {
                // reverse order: later splits must be undone first (pieces of pieces)
                for (int i = _splits.Length - 1; i >= 0; i--)
                {
                    var (orig, pieces) = _splits[i];
                    foreach (var p in pieces) _s.DetachStroke(p);
                    _s.AttachStroke(orig);
                }
            }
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
            _s.DetachAllStrokes();
        }
        public void Undo()
        {
            if (_saved == null) return;
            foreach (var st in _saved) _s.AttachStroke(st);
        }
    }

    public byte[] SerializeStrokes() => InkFlow.Core.Serialization.StrokeCodec.Encode(_strokes);

    public void LoadStrokes(byte[] data)
    {
        DetachAllStrokes();
        foreach (var s in InkFlow.Core.Serialization.StrokeCodec.Decode(data))
        {
            if (s.Id >= _nextStrokeId) _nextStrokeId = s.Id + 1;
            AttachStroke(s);
        }
    }

    // ---------------- visual plumbing ----------------

    protected override int VisualChildrenCount => 3;
    protected override Visual GetVisualChild(int index) => index switch
    {
        0 => _bgLayer, 1 => _strokeLayer, _ => _liveVisual,
    };
}
