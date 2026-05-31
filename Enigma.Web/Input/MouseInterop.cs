using Enigma.Web.Pages;
using Microsoft.JSInterop;

namespace Enigma.Web.Input;

public static class MouseInterop
{
    [JSInvokable("UpdateMouse")]
    public static void UpdateMouse(int x, int y)
    {
        BrowserMouse.X = x;
        BrowserMouse.Y = y;
    }

    [JSInvokable("MouseDown")]
    public static void MouseDown()
    {
        BrowserMouse.LeftButton = true;
    }

    [JSInvokable("MouseUp")]
    public static void MouseUp()
    {
        BrowserMouse.LeftButton = false;
    }
}