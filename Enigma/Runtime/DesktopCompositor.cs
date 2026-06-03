using System.Diagnostics;

namespace Enigma.Runtime;

public class DesktopCompositor
{
    private CharCell[,] _canvas;

    private readonly int _width;

    private readonly int _height;
    public VMWindow? ExclusiveWindow { get; set; }
    public CharCell[,] Canvas => _canvas;
    private readonly List<DirtyRect> _dirtyRects = new();

    public DesktopCompositor(
        int width,
        int height)
    {
        _width = width;
        _height = height;

        _canvas =
            new CharCell[width, height];
    }
    public IReadOnlyList<DirtyRect> DirtyRects => _dirtyRects;
    public void Invalidate(
    int x,
    int y,
    int width,
    int height)
    {
        _dirtyRects.Add(
            new DirtyRect(
                x,
                y,
                width,
                height));
    }
    public void Clear()
    {
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                _canvas[x, y] = new CharCell
                {
                    Char = ' ',
                    AnsiColor = "\x1b[37m"
                };
            }
        }
    }

    public void Compose(List<VMWindow> windows)
    {
        var sw = Stopwatch.StartNew();

        _dirtyRects.Clear();

        Invalidate(
            0,
            0,
            _width,
            _height);

        sw.Restart();

        Clear();

        Console.WriteLine(
            $"CLEAR={sw.ElapsedMilliseconds}ms");

        sw.Restart();

        if (ExclusiveWindow != null)
        {
            ExclusiveWindow.RenderToGlobalCanvas(
                _canvas,
                _width,
                _height);

            Console.WriteLine(
                $"EXCLUSIVE={sw.ElapsedMilliseconds}ms");

            return;
        }

        foreach (WindowLayerType layer in Enum.GetValues<WindowLayerType>())
        {
            long layerStart =
                Environment.TickCount64;

            foreach (var window in windows)
            {
                if (window.Layer != layer)
                    continue;

                window.RenderToGlobalCanvas(
                    _canvas,
                    _width,
                    _height);
            }

            Console.WriteLine(
                $"LAYER {layer} = {Environment.TickCount64 - layerStart}ms");
        }
    }

    private bool Intersects(
    VMWindow a,
    VMWindow b)
    {
        return
            a.X < b.X + b.Width &&
            a.X + a.Width > b.X &&
            a.Y < b.Y + b.Height &&
            a.Y + a.Height > b.Y;
    }
}