namespace Enigma.Web.Rendering;

public class BrowserCell
{
    public char Char { get; set; }
    public override string ToString()
    {
        return Char.ToString();
    }
    public byte FR { get; set; }
    public byte FG { get; set; }
    public byte FB { get; set; }

    public byte BR { get; set; }
    public byte BG { get; set; }
    public byte BB { get; set; }
}