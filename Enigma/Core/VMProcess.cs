using Enigma.Compiler;
using Enigma.Core;
using System;
using System.Collections.Generic;

namespace Enigma.Runtime;

public record struct ActivationFrame(int ReturnAddress, object[] Locals, int SavedSP);
public enum ProcessState { Ready, Running, Suspended, Terminated }

public class VMProcess
{
    public int Id { get; }
    public string Name { get; }
    public byte[] Code { get; }
    public object[] ConstantPool { get; }

    // NUOVO: Tabella dei metodi del processo
    public Dictionary<string, (int Address, byte ParamCount)> MethodTable { get; }
    public object[] Globals { get; } = new object[1024];
    public int PC { get; set; } = 0;
    public object[] Stack { get; } = new object[4096];
    public int SP { get; set; } = 0;
    public object[] Locals { get; set; } = new object[1024];
    public Stack<ActivationFrame> CallStack { get; } = new Stack<ActivationFrame>();
    public Queue<SysMessage> Inbox { get; } = new Queue<SysMessage>();
    public ProcessState State { get; set; } = ProcessState.Ready;
    // In VMProcess.cs -> sostituisci la proprietà WakeUpTime con questa:
    public long WakeUpTick { get; set; } = 0; // Tempo espresso in Tick di clock hardware (ms)
    public int PID { get; set; }
    public ProcessMode Mode { get; set; } = ProcessMode.Normal;
    /// <summary>
    /// 
    /// </summary>
    public bool IsBackgroundService { get; }

    private readonly Queue<WindowMessage> _windowMessages = new();

    public VMProcess(int id, string name, byte[] code, object[] constantPool, Dictionary<string, (int, byte)> methodTable, int entryPoint, bool isService)
    {
        Id = id; Name = name; Code = code; ConstantPool = constantPool; MethodTable = methodTable;
        PC = entryPoint;
        IsBackgroundService = isService; // <--- REGISTRATO NEL KERNEL
    }
    /// <summary>
    /// 
    /// </summary>
    /// <param name="message"></param>
    public void EnqueueWindowMessage( WindowMessage message)
    {
        lock (_windowMessages)
        {
            _windowMessages.Enqueue(message);
        }
    }
    public bool TryDequeueWindowMessage(
        out WindowMessage? message)
    {
        lock (_windowMessages)
        {
            if (_windowMessages.Count > 0)
            {
                message = _windowMessages.Dequeue();
                return true;
            }
        }

        message = null;
        return false;
    }
}