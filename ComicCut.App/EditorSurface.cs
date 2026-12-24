using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ComicCut.Core;
using Geometry = ComicCut.Core.Geometry;

namespace ComicCut.Desktop;

public sealed class EditorSurface : FrameworkElement
{
    private readonly EditorSession s;
    private readonly EditorWindow window;
    private static readonly Brush Dim = new SolidColorBrush(Color.FromArgb(125, 10, 12, 21));
    private static readonly Brush Bright = new SolidColorBrush(Color.FromRgb(179, 155, 255));
    private static readonly Brush White = Brushes.White;
    private static readonly Pen Outline = new(Bright, 1.6);
    private static readonly Pen Guide = new(new SolidColorBrush(Color.FromArgb(210, 118, 226, 255)), 1) { DashStyle = DashStyles.Dash };
    private static readonly Pen GridPen = new(new SolidColorBrush(Color.FromArgb(65, 200, 190, 245)), 0.6);
    private int dragVertex = -1;
    private int hoverVertex = -1, hoverEdge = -1;
    private PointD dragOrigin;
    private PointD[] dragShape = [];
    private bool creating;
    private readonly FreehandStroke stroke = new();
    public EditorSurface(EditorSession session, EditorWindow window)
    {
        s = session; this.window = window; Focusable = true; Cursor = Cursors.Cross;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        MouseMove += Move; MouseLeftButtonDown += Down; MouseLeftButtonUp += Up;
        MouseRightButtonDown += Right; MouseWheel += Wheel;
        MouseLeave += (_, _) => { if (!IsMouseCaptured) { hoverVertex = hoverEdge = -1; s.CursorVisible = false; s.Refresh(); } };
        LostMouseCapture += (_, _) => { if (s.Dragging) EndDrag(); };
    }
    // Scale and offset map image pixels into this window's device-independent units.
    private Viewport View()
    {
        if (window.Screen is not null && s.ScreenBounds is { } bounds && PresentationSource.FromVisual(this) is { } source)
        {
            var origin = PointToScreen(new Point(0, 0));
            var dpi = source.CompositionTarget.TransformToDevice;
            return Viewport.Screen(dpi.M11, dpi.M22, bounds.X, bounds.Y, origin.X, origin.Y);
        }
        return Viewport.Fit(ActualWidth, ActualHeight, s.Image.Width, s.Image.Height);
    }
    public Point ModelToView(PointD p)
    { var q = View().ToView(p); return new(q.X, q.Y); }
    private PointD ViewToModel(Point p)
    => View().ToImage(new(p.X, p.Y));
    private PointD MousePoint(MouseEventArgs e) => Geometry.Clamp(ViewToModel(e.GetPosition(this)), s.Image.Width, s.Image.Height);
    private double Tolerance => 8 / View().Scale;
    private int Vertex(PointD p)
    {
        int best = -1; double distance = Tolerance;
        for (int i = 0; i < s.Selection.Points.Count; i++)
        {
            double d = p.Distance(s.Selection.Points[i]);
            if (d <= distance) { distance = d; best = i; }
        }
        return best;
    }
    private int Edge(PointD p)
    {
        var points = s.Selection.Points; int best = -1; double distance = Tolerance;
        int count = s.Selection.Closed ? points.Count : Math.Max(0, points.Count - 1);
        for (int i = 0; i < count; i++)
        {
            double d = p.Distance(Geometry.Project(p, points[i], points[(i + 1) % points.Count]));
            if (d <= distance) { distance = d; best = i; }
        }
        return best;
    }
    private void Down(object sender, MouseButtonEventArgs e)
    {
        Focus(); var p = MousePoint(e); s.Cursor = p; s.CursorVisible = true;
        int vertex = Vertex(p);
        if (!s.Selection.Closed && s.Selection.Points.Count >= 3 && (vertex == 0 || e.ClickCount == 2))
        { s.Finish(); e.Handled = true; return; }
        if (vertex >= 0)
        {
            s.Selection.Checkpoint(); dragVertex = vertex; s.ActiveVertex = vertex;
            dragOrigin = s.Selection.Points[vertex]; BeginDrag(); return;
        }
        if (s.Mode == SelectionMode.Polygon)
        {
            int edge = Edge(p);
            s.Selection.Checkpoint();
            if (edge >= 0)
            {
                var q = Geometry.Project(p, s.Selection.Points[edge], s.Selection.Points[(edge + 1) % s.Selection.Points.Count]);
                s.Selection.Points.Insert(edge + 1, new(Math.Round(q.X), Math.Round(q.Y)));
                dragVertex = edge + 1; s.ActiveVertex = dragVertex; dragOrigin = s.Selection.Points[dragVertex]; BeginDrag();
            }
            else if (!s.Selection.Closed)
            {
                var q = s.Place(p, Tolerance, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                s.Selection.Points.Add(q); s.ActiveVertex = -1;
            }
            else { s.Selection.Points.Clear(); s.Selection.Closed = false; s.Selection.Points.Add(s.Snap(p, Tolerance)); s.ActiveVertex = -1; }
        }
        else
        {
            s.Selection.Checkpoint(); s.Selection.Points.Clear(); s.Selection.Closed = false; s.ActiveVertex = -1;
            s.Anchor = s.Snap(p, Tolerance); s.Selection.Points.Add(s.Anchor); stroke.Reset(); creating = true; BeginDrag();
        }
        s.Refresh(); e.Handled = true;
    }
    private void BeginDrag()
    { dragShape = s.Selection.Points.ToArray(); s.Dragging = true; Mouse.Capture(this); s.Refresh(); }
    private void Move(object sender, MouseEventArgs e)
    {
        var p = MousePoint(e); s.Cursor = p; s.CursorVisible = true;
        if (s.Dragging)
        {
            if (dragVertex >= 0)
            {
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                {
                    if (Math.Abs(p.X - dragOrigin.X) >= Math.Abs(p.Y - dragOrigin.Y)) p = new(p.X, dragOrigin.Y);
                    else p = new(dragOrigin.X, p.Y);
                    p = new(Math.Round(p.X), Math.Round(p.Y));
                }
                else p = s.Snap(p, Tolerance, dragVertex);
                if (s.App.Prefs.Orthogonal && s.Selection.Closed && Geometry.IsOrthogonal(dragShape))
                {
                    var moved = Geometry.MoveOrthogonalVertex(dragShape, dragVertex, p);
                    for (int i = 0; i < moved.Length; i++) s.Selection.Points[i] = moved[i];
                }
                else s.Selection.Points[dragVertex] = p;
            }
            else if (creating && s.Mode == SelectionMode.Rectangle)
            {
                p = s.Snap(p, Tolerance);
                s.Selection.Points.Clear();
                s.Selection.Points.AddRange([s.Anchor, new(p.X, s.Anchor.Y), p, new(s.Anchor.X, p.Y)]);
            }
            else if (creating && s.Mode == SelectionMode.Freehand)
            {
                stroke.Append(s.Selection.Points, p, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), 2 / View().Scale);
            }
        }
        else
        {
            hoverVertex = Vertex(p); hoverEdge = hoverVertex >= 0 ? -1 : Edge(p);
            Cursor = hoverVertex >= 0 ? Cursors.SizeAll : hoverEdge >= 0 ? Cursors.Pen : Cursors.Cross;
        }
        s.Refresh();
    }
    private void Up(object sender, MouseButtonEventArgs e) { if (s.Dragging) EndDrag(); e.Handled = true; }
    private void EndDrag()
    {
        if (creating)
        {
            s.Selection.Closed = s.Selection.Points.Count >= 3 && Geometry.Bounds(s.Selection.Points, s.Image.Width, s.Image.Height) is var b && b.Width > 0 && b.Height > 0;
            creating = false;
        }
        s.Dragging = false; dragVertex = -1;
        stroke.Reset();
        if (IsMouseCaptured) ReleaseMouseCapture();
        s.Refresh();
    }
    private void Right(object sender, MouseButtonEventArgs e)
    {
        int v = Vertex(MousePoint(e));
        if (v >= 0)
        {
            s.Selection.Checkpoint(); s.Selection.Points.RemoveAt(v); s.ActiveVertex = -1;
            if (s.Selection.Points.Count < 3) s.Selection.Closed = false;
        }
        else s.Finish();
        s.Refresh(); e.Handled = true;
    }
    private void Wheel(object sender, MouseWheelEventArgs e)
    { s.Zoom = Math.Clamp(s.Zoom + (e.Delta > 0 ? 2 : -2), 2, 32); s.Refresh(); e.Handled = true; }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var view = View(); double scale = view.Scale;
        var imageRect = new Rect(view.X, view.Y, s.Image.Width * scale, s.Image.Height * scale);
        dc.DrawRectangle(Brushes.Black, null, new Rect(RenderSize));
        dc.DrawImage(s.Bitmap, imageRect);
        var points = s.Selection.Points.Select(ModelToView).ToList();
        if (!s.Selection.Closed && s.CursorVisible && !s.Dragging && points.Count > 0 && s.Mode == SelectionMode.Polygon)
        {
            var next = s.Place(s.Cursor, Tolerance, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            points.Add(ModelToView(next));
            var first = s.Selection.Points[0];
            if (s.App.Prefs.Orthogonal && next.X != first.X && next.Y != first.Y)
                points.Add(ModelToView(new(first.X, next.Y)));
        }
        System.Windows.Media.Geometry? shape = null;
        if (points.Count >= 3)
        {
            var geom = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(points[0], true, true);
                ctx.PolyLineTo(points.Skip(1).ToList(), true, false);
            }
            geom.Freeze(); shape = geom;
        }
        var viewport = new RectangleGeometry(new Rect(RenderSize));
        if (shape is null) dc.DrawRectangle(Dim, null, new Rect(RenderSize));
        else
        {
            dc.DrawGeometry(Dim, null, new CombinedGeometry(GeometryCombineMode.Exclude, viewport, shape));
            dc.DrawGeometry(null, Outline, shape);
        }
        if (points.Count == 2) dc.DrawLine(Outline, points[0], points[1]);
        if (!s.Dragging && hoverEdge >= 0 && hoverEdge < s.Selection.Points.Count)
        {
            int next = (hoverEdge + 1) % s.Selection.Points.Count;
            dc.DrawLine(new Pen(Bright, 3), ModelToView(s.Selection.Points[hoverEdge]), ModelToView(s.Selection.Points[next]));
        }
        if (s.App.Prefs.ShowGrid) DrawGrid(dc, imageRect, scale);
        if (s.App.Prefs.Align && s.CursorVisible && s.Dragging && dragVertex >= 0)
        {
            var p = s.Selection.Points[dragVertex]; var v = ModelToView(p);
            foreach (var q in s.Selection.Points.Where((_, i) => i != dragVertex))
            {
                if (Math.Abs(p.X - q.X) < 0.1) dc.DrawLine(Guide, new(v.X, 0), new(v.X, ActualHeight));
                if (Math.Abs(p.Y - q.Y) < 0.1) dc.DrawLine(Guide, new(0, v.Y), new(ActualWidth, v.Y));
            }
        }
        for (int i = 0; i < s.Selection.Points.Count; i++)
        {
            var p = ModelToView(s.Selection.Points[i]); bool active = i == s.ActiveVertex || (!s.Dragging && i == hoverVertex);
            dc.DrawEllipse(active ? Bright : White, new Pen(Bright, 1.5), p, active ? 5 : 3.5, active ? 5 : 3.5);
        }
        if (s.Selection.Closed)
        {
            var b = Geometry.Bounds(s.Selection.Points, s.Image.Width, s.Image.Height);
            var at = ModelToView(new(b.X, b.Y));
            Badge(dc, b.Width + " × " + b.Height + " px", new(Math.Max(4, at.X), Math.Max(4, at.Y - 26)));
        }
        if (s.CursorVisible)
        {
            var cursor = ModelToView(s.Cursor);
            if (cursor.X >= 0 && cursor.Y >= 0 && cursor.X <= ActualWidth && cursor.Y <= ActualHeight)
                Magnifier(dc, cursor);
        }
    }
    private void DrawGrid(DrawingContext dc, Rect rect, double scale)
    {
        int step = s.App.Prefs.Grid;
        while (step * scale < 7) step *= 2;
        var visible = Rect.Intersect(rect, new Rect(RenderSize));
        if (visible.IsEmpty) return;
        double startX = rect.X + Math.Ceiling((visible.Left - rect.X) / (step * scale)) * step * scale;
        double startY = rect.Y + Math.Ceiling((visible.Top - rect.Y) / (step * scale)) * step * scale;
        for (double x = startX; x <= visible.Right; x += step * scale) dc.DrawLine(GridPen, new(x, visible.Top), new(x, visible.Bottom));
        for (double y = startY; y <= visible.Bottom; y += step * scale) dc.DrawLine(GridPen, new(visible.Left, y), new(visible.Right, y));
    }
    private static FormattedText Text(string text, double size) => new(text, System.Globalization.CultureInfo.InvariantCulture,
        FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, Brushes.White, 1);
    private static void Badge(DrawingContext dc, string text, Point p)
    {
        var t = Text(text, 11);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(29, 27, 44)), null, new Rect(p.X, p.Y, t.Width + 14, 22), 5, 5);
        dc.DrawText(t, new(p.X + 7, p.Y + 3));
    }
    private void Magnifier(DrawingContext dc, Point cursor)
    {
        const double size = 144, footer = 42, gap = 22;
        double x = cursor.X + gap, y = cursor.Y + gap;
        if (x + size + 8 > ActualWidth) x = cursor.X - size - gap;
        if (y + size + footer + 8 > ActualHeight) y = cursor.Y - size - footer - gap;
        x = Math.Clamp(x, 2, Math.Max(2, ActualWidth - size - 2));
        y = Math.Clamp(y, 2, Math.Max(2, ActualHeight - size - footer - 2));
        var box = new Rect(x, y, size, size);
        int px = Math.Clamp((int)Math.Floor(s.Cursor.X), 0, s.Image.Width - 1);
        int py = Math.Clamp((int)Math.Floor(s.Cursor.Y), 0, s.Image.Height - 1);
        int zoom = s.Zoom;
        double cell = zoom; // DIPs per source pixel in the loupe
        double ox = x + size / 2 - (px + 0.5) * cell, oy = y + size / 2 - (py + 0.5) * cell;
        int left = Math.Clamp((int)Math.Floor((x - ox) / cell), 0, s.Image.Width);
        int top = Math.Clamp((int)Math.Floor((y - oy) / cell), 0, s.Image.Height);
        int right = Math.Clamp((int)Math.Ceiling((x + size - ox) / cell), left, s.Image.Width);
        int bottom = Math.Clamp((int)Math.Ceiling((y + size - oy) / cell), top, s.Image.Height);
        dc.PushClip(new RectangleGeometry(box)); dc.DrawRectangle(Brushes.Black, null, box);
        if (right > left && bottom > top)
        {
            var crop = new CroppedBitmap(s.Bitmap, new Int32Rect(left, top, right - left, bottom - top));
            dc.DrawImage(crop, new Rect(ox + left * cell, oy + top * cell, (right - left) * cell, (bottom - top) * cell));
            if (zoom >= 6)
            {
                for (int i = left; i <= right; i++) dc.DrawLine(GridPen, new(ox + i * cell, y), new(ox + i * cell, y + size));
                for (int i = top; i <= bottom; i++) dc.DrawLine(GridPen, new(x, oy + i * cell), new(x + size, oy + i * cell));
            }
            double cx = x + size / 2, cy = y + size / 2;
            dc.DrawLine(Guide, new(x, cy), new(x + size, cy)); dc.DrawLine(Guide, new(cx, y), new(cx, y + size));
            dc.DrawRectangle(null, new Pen(Bright, 2), new Rect(cx - cell / 2, cy - cell / 2, cell, cell));
        }
        dc.Pop();
        dc.DrawRectangle(null, new Pen(Bright, 1.5), new Rect(x, y, size, size + footer));
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(29, 27, 44)), null, new Rect(x, y + size, size, footer));
        int index = (py * s.Image.Width + px) * 4;
        var p = s.Image.Pixels;
        string color = "#" + p[index + 2].ToString("X2") + p[index + 1].ToString("X2") + p[index].ToString("X2");
        dc.DrawText(Text(px + ", " + py + "   ·   " + zoom + "×", 11), new(x + 6, y + size + 3));
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(p[index + 2], p[index + 1], p[index])), new Pen(White, 0.7), new Rect(x + 7, y + size + 22, 12, 12));
        dc.DrawText(Text(color, 11), new(x + 24, y + size + 19));
    }
}
