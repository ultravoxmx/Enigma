using Enigma.Graphics;

namespace Enigma.Core;

public sealed class VMButton
{
    public int Id { get; set; }

    public int X { get; set; }

    public int Y { get; set; }

    public string Text { get; set; } = "";

    public int Width =>
        Text.Length + 4;

    public bool Contains(
        int mouseX,
        int mouseY)
    {
        return mouseY == Y &&
               mouseX >= X &&
               mouseX < X + Width;
    }

    public EnigmaColor BackgroundColor { get; set; }
    = new EnigmaColor(0, 0, 128);

    public EnigmaColor PressedColor { get; set; }
        = new EnigmaColor(0, 0, 255);

    public bool IsPressed { get; set; }
}