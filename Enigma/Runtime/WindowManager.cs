namespace Enigma.Runtime;

public class WindowManager
{
    private readonly List<VMWindow> _windows = new();

    public IReadOnlyList<VMWindow> Windows => _windows;

    public void Add(VMWindow window)
    {
        _windows.Add(window);
    }

    public void Remove(VMWindow window)
    {
        _windows.Remove(window);
    }

    public bool Contains(VMWindow window)
    {
        return _windows.Contains(window);
    }

    public VMWindow? FindById(int id)
    {
        return _windows.FirstOrDefault(x => x.Id == id);
    }
}