using Enigma.Runtime;

namespace Enigma.Platform;

public class WindowsConsoleInput : IInput
{
    private int _mouseX;

    private int _mouseY;

    private bool _leftButton;

    public int MouseX => _mouseX;

    public int MouseY => _mouseY;

    public bool LeftButton => _leftButton;

    public bool KeyAvailable()
    {
        return Console.KeyAvailable;
    }

    public ConsoleKeyInfo ReadKey(bool intercept)
    {
        return Console.ReadKey(intercept);
    }

    public void UpdateMouse()
    {
        ConsoleMouse.UpdateMouseState(
            out _mouseX,
            out _mouseY,
            out _leftButton);
    }
}