using Enigma.Graphics;
using Enigma.Runtime;
using System.Text;

namespace Enigma.Platform;

public class WindowsConsoleRenderer : IRenderer
{
    private CharCell[,]? _frontBuffer;

    private int _bufferWidth;

    private int _bufferHeight;
    /// <summary>
    /// 
    /// </summary>
    /// <param name="color"></param>
    /// <returns></returns>
    private string ToAnsi(EnigmaColor color)
    {
        if (color.R == 255 &&
            color.G == 255 &&
            color.B == 255)
            return "\x1b[37m";

        if (color.R == 255 &&
            color.G == 0 &&
            color.B == 0)
            return "\x1b[31m";

        if (color.R == 0 &&
            color.G == 255 &&
            color.B == 0)
            return "\x1b[32m";

        if (color.R == 0 &&
            color.G == 0 &&
            color.B == 255)
            return "\x1b[34m";

        return "\x1b[37m";
    }
    public void Render(
    CharCell[,] canvas,
    int width,
    int height,
    IReadOnlyList<DirtyRect> dirtyRects)
    {
        EnsureBuffers(width, height);

        // Optimization: Only write ANSI color codes when the color changes
        string lastColor = "";

        foreach (var rect in dirtyRects)
        {
            int maxX =
                Math.Min(rect.X + rect.Width, width);

            int maxY =
                Math.Min(rect.Y + rect.Height, height);

            for (int y = rect.Y; y < maxY; y++)
            {
                int x = rect.X;

                while (x < maxX)
                {
                    var startCell = canvas[x, y];

                    var oldCell = _frontBuffer![x, y];

                    bool changed =
                        startCell.Char != oldCell.Char ||
                        startCell.AnsiColor != oldCell.AnsiColor;

                    if (!changed)
                    {
                        x++;
                        continue;
                    }

                    string ansi =
                        !string.IsNullOrEmpty(startCell.AnsiColor)
                            ? startCell.AnsiColor
                            : ToAnsi(startCell.Foreground);

                    var sb = new StringBuilder();

                    int startX = x;

                    while (x < maxX)
                    {
                        var cell = canvas[x, y];

                        var front = _frontBuffer[x, y];

                        bool sameChanged =
                            cell.Char != front.Char ||
                            cell.AnsiColor != front.AnsiColor;

                        string currentAnsi =
                            !string.IsNullOrEmpty(cell.AnsiColor)
                                ? cell.AnsiColor
                                : ToAnsi(cell.Foreground);

                        if (!sameChanged || currentAnsi != ansi)
                            break;

                        sb.Append(cell.Char);

                        _frontBuffer[x, y] = cell;

                        x++;
                    }

                    Console.SetCursorPosition(startX, y);

                    if (ansi != lastColor)
                    {
                        Console.Write(ansi);
                        lastColor = ansi;
                    }

                    Console.Write(sb.ToString());
                }
            }
        }

        Console.Write("\x1b[0m");
    }

    private void EnsureBuffers(int width, int height)
    {
        if (_frontBuffer == null ||
            width != _bufferWidth ||
            height != _bufferHeight)
        {
            _bufferWidth = width;
            _bufferHeight = height;

            _frontBuffer =
                new CharCell[width, height];
        }
    }

    public void ProcessEvents()
    {
        throw new NotImplementedException();
    }
}