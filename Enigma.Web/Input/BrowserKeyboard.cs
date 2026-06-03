using System.Collections.Concurrent;

namespace Enigma.Web.Input;

public static class BrowserKeyboard
{
    private static readonly ConcurrentQueue<ConsoleKeyInfo> _queue =
        new();

    public static void Enqueue(ConsoleKeyInfo key)
    {
        _queue.Enqueue(key);
    }

    public static bool TryDequeue(
        out ConsoleKeyInfo key)
    {
        return _queue.TryDequeue(out key);
    }
}