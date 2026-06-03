using Enigma.Platform;
using Enigma.Web.Pages;
using Microsoft.JSInterop;

namespace Enigma.Web.Input;

public sealed class BrowserInput : IInput
{
    private readonly IJSRuntime _js;
    private int _mouseX, _mouseY;
    private bool _leftButton;
    private readonly Queue<ConsoleKeyInfo> _keys = new();
    private ConsoleKeyInfo? _pendingKey;
    public BrowserInput(IJSRuntime js)
    {
        _js = js;
    }

    public void UpdateMouse()
    {
        _mouseX = BrowserMouse.X;
        _mouseY = BrowserMouse.Y;
        _leftButton = BrowserMouse.LeftButton;
    }

    public bool KeyAvailable()
    {
        if (_pendingKey != null)
            return true;

        if (BrowserKeyboard.TryDequeue(
            out var key))
        {
            _pendingKey = key;
            return true;
        }

        return false;
    }

    public ConsoleKeyInfo ReadKey(bool intercept)
    {
        var key = _pendingKey ?? default;

        _pendingKey = null;

        return key;
    }

    public int MouseX => _mouseX;
    public int MouseY => _mouseY;
    public bool LeftButton => _leftButton;

    // Gli altri metodi rimangono uguali...

    private class MouseState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public bool Left { get; set; }
    }
}