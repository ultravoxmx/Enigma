using Enigma.Core;

namespace Enigma.Runtime;

public class VirtualMachine
{
    // Usiamo tipi nativi object per gestire polimorfismo dinamico (Stringhe e Int)
    private readonly object[] _stack = new object[1024];
    private int _sp = 0; // Stack Pointer

    private object[] _locals = new object[256];
    private object[] _constantPool = Array.Empty<object>();


}
