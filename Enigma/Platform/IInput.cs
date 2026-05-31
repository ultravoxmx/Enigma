namespace Enigma.Platform;

public interface IInput
{
    bool KeyAvailable();

    ConsoleKeyInfo ReadKey(bool intercept);

    void UpdateMouse();

    int MouseX { get; }

    int MouseY { get; }

    bool LeftButton { get; }
}