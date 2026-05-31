using Enigma.Runtime;

namespace Enigma.Platform;

public interface IRenderer
{
    public void Render(
    CharCell[,] canvas,
    int width,
    int height,
    IReadOnlyList<DirtyRect> dirtyRects);
    void ProcessEvents();
}