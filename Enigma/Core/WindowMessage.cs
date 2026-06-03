namespace Enigma.Core;

public sealed class WindowMessage
{
    public int SenderWindowId { get; set; }

    public int TargetProcessId { get; set; }

    public WindowMessageType Type { get; set; }

    public object? Payload { get; set; }
}