using System;
using System.Runtime.InteropServices;

namespace Enigma.Runtime;

public static class ConsoleMouse
{
    private const int STD_INPUT_HANDLE = -10;
    private const uint ENABLE_MOUSE_INPUT = 0x0010;
    private const uint ENABLE_EXTENDED_FLAGS = 0x0080;
    private const uint ENABLE_QUICK_EDIT_MODE = 0x0040;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool PeekConsoleInput(IntPtr hConsoleInput, [Out] INPUT_RECORD[] lpBuffer, uint nLength, out uint lpNumberOfEventsRead);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool ReadConsoleInput(IntPtr hConsoleInput, [Out] INPUT_RECORD[] lpBuffer, uint nLength, out uint lpNumberOfEventsRead);

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUT_RECORD
    {
        [FieldOffset(0)] public ushort EventType;
        [FieldOffset(4)] public MOUSE_EVENT_RECORD MouseEvent;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSE_EVENT_RECORD
    {
        public COORD MousePosition;
        public uint ButtonState;
        public uint ControlKeyState;
        public uint EventFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct COORD
    {
        public short X;
        public short Y;
    }

    private static IntPtr _inHandle;

    // Memorizziamo lo stato per non perderlo tra un tick e l'altro
    private static int _lastX = -1;
    private static int _lastY = -1;
    private static bool _lastLeftPressed = false;

    public static void Initialize()
    {
        _inHandle = GetStdHandle(STD_INPUT_HANDLE);
        if (GetConsoleMode(_inHandle, out uint mode))
        {
            uint newMode = (mode | ENABLE_MOUSE_INPUT) & ~ENABLE_QUICK_EDIT_MODE;
            SetConsoleMode(_inHandle, newMode | ENABLE_EXTENDED_FLAGS);
        }

        // \x1b[?1003h -> ATTIVAZIONE DA KERNEL DEL TRACCIAMENTO TOTALE (Clic + Rilascio + Movimento Continuo)
        Console.Write("\x1b[?1003h");
    }

    public static void Shutdown()
    {
        Console.Write("\x1b[?1003l"); // Disattiva il tracking totale
    }

    public static bool UpdateMouseState(out int x, out int y, out bool isLeftPressed)
    {
        if (_inHandle == IntPtr.Zero)
        {
            x = _lastX; y = _lastY; isLeftPressed = _lastLeftPressed;
            return false;
        }

        uint numEvents = 0;
        INPUT_RECORD[] record = new INPUT_RECORD[1];

        PeekConsoleInput(_inHandle, record, 1, out numEvents);

        // Se non ci sono nuovi eventi hardware, restituisce l'ultimo stato memorizzato con successo
        if (numEvents == 0)
        {
            x = _lastX; y = _lastY; isLeftPressed = _lastLeftPressed;
            return false;
        }

        // MODIFICATO: Dichiarazione unificata e pulita della variabile booleana
        bool hasMovedOChanged = false;

        while (numEvents > 0)
        {
            if (ReadConsoleInput(_inHandle, record, 1, out numEvents) && numEvents > 0)
            {
                if (record[0].EventType == 0x0002) // MOUSE_EVENT
                {
                    var mouseEvent = record[0].MouseEvent;

                    _lastX = mouseEvent.MousePosition.X;
                    _lastY = mouseEvent.MousePosition.Y;

                    // Verifica se il tasto sinistro è mantenuto premuto (bit 1 attivo)
                    _lastLeftPressed = (mouseEvent.ButtonState & 1) == 1;
                    hasMovedOChanged = true;
                }
            }
            PeekConsoleInput(_inHandle, record, 1, out numEvents);
        }

        x = _lastX; y = _lastY; isLeftPressed = _lastLeftPressed;
        return hasMovedOChanged;
    }

}
