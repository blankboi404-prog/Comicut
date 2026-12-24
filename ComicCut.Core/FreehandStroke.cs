namespace ComicCut.Core;

// Shift replaces the current freehand tail with a straight segment.
public sealed class FreehandStroke
{
    private int lineStart = -1;
    public void Reset() => lineStart = -1;
    public void Append(List<PointD> points, PointD pointer, bool shift, double spacing)
    {
        var p = new PointD(Math.Round(pointer.X), Math.Round(pointer.Y));
        if (points.Count == 0) { points.Add(p); return; }
        if (shift)
        {
            if (lineStart < 0 || lineStart >= points.Count) lineStart = points.Count - 1;
            if (points.Count > lineStart + 1) points.RemoveRange(lineStart + 1, points.Count - lineStart - 1);
            if (points[lineStart] != p) points.Add(p);
        }
        else
        {
            lineStart = -1;
            if (points[^1].Distance(p) >= spacing) points.Add(p);
        }
    }
}
