using Enigma.Compiler;
using Enigma.Core;
using Enigma.Graphics;
using Enigma.Platform;
using System.Diagnostics;

namespace Enigma.Runtime;

public class SchedulerVM
{
    private readonly HttpClient? _httpClient;
    private readonly WindowManager _windowManager = new();
    private readonly List<VMProcess> _processes = new();
    private readonly List<VMWindow> _globalWindows = new();
    private readonly IRenderer _renderer;

    private readonly IInput _input;

    private int _nextProcessId = 1;
    private int _nextWindowId = 1;

    private const int CanvasWidth = 90;
    private const int CanvasHeight = 40;
    //private readonly CharCell[,] _desktopCanvas = new CharCell[CanvasWidth, CanvasHeight];
    private readonly DesktopCompositor _compositor;

    private FileSystemWatcher? _kernelWatcher;
    // In SchedulerVM.cs -> Proprietà di stato del Drag and Drop da inserire nella classe
    private VMWindow _draggedWindow = null;
    private VMWindow _resizedWindow = null;
    private VMButton? _pressedButton;
    private VMWindow? _pressedButtonWindow;

    private int _dragOffsetX = 0;
    private int _dragOffsetY = 0;
    // In SchedulerVM.cs -> Variabili di stato per il ridimensionamento

    private bool _wasLeftPressed;
    private bool _desktopDirty = true;
    private VMProcess? _exclusiveProcess;
    private bool _initialized;
    private int _pendingExclusivePid = -1;
    private readonly bool _isWeb;

    //public SchedulerVM(
    //IRenderer renderer,
    //IInput input,
    //bool isWeb = true)
    //{
    //    _renderer = renderer;
    //    _input = input;
    //    _isWeb = isWeb;

    //    _compositor =
    //        new DesktopCompositor(
    //            CanvasWidth,
    //            CanvasHeight);
    //}

    public SchedulerVM()
    {
        //
        // SDL BACKEND
        //
        var sdl =
            new SDLRenderer(
                CanvasWidth,
                CanvasHeight);

        _renderer = sdl;

        _input = sdl;

        //
        // DESKTOP COMPOSITOR
        //
        _compositor =
            new DesktopCompositor(
                CanvasWidth,
                CanvasHeight);
    }
    public SchedulerVM(
        IRenderer renderer,
        IInput input,
        HttpClient? httpClient = null,
        bool isWeb = true)
    {
        _renderer = renderer;
        _input = input;
        _isWeb = isWeb;
        _httpClient = httpClient;

        _compositor =
            new DesktopCompositor(
                CanvasWidth,
                CanvasHeight);
    }

    // ==========================================
    /// <summary>
    /// 
    /// </summary>
    public CharCell[,] Canvas
    {
        get
        {
            return _compositor.Canvas;
        }
    }

    // ==========================================
    /// <summary>
    /// 
    /// </summary>
    public void Start()
    {
        if (_initialized)
            return;

        _initialized = true;

        if (!_isWeb)
        {
            InitializeKernelTaskWatcher();

            string watchPath =
                Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "tasks");

            LogKernelMessage(
                $"[OS KERNEL] Pronto. Trascina i file .eng dentro la cartella: {watchPath}");
        }
        else
        {
            LogKernelMessage(
                "[OS KERNEL] Avvio ambiente Web.");
        }

        _ = LoadBootScriptAsync();
    }

    private async Task LoadBootScriptAsync()
    {
        try
        {
            int pid =
                await LoadEngScriptAsync("system/boot.eng");

            LogKernelMessage(
                $"[KERNEL] boot.eng avviato (PID {pid})");
        }
        catch (Exception ex)
        {
            LogKernelMessage(
                $"[KERNEL] Errore boot.eng: {ex.Message}");
        }
    }

    private async Task<int> LoadEngScriptAsync(
    string scriptPath)
    {
        string source;

        if (_isWeb)
        {
            if (_httpClient == null)
                throw new Exception(
                    "HttpClient non configurato.");

            source =
                await _httpClient.GetStringAsync(
                    scriptPath);
        }
        else
        {
            string fullPath =
                Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    scriptPath);

            if (!File.Exists(fullPath))
                throw new FileNotFoundException(
                    fullPath);

            source =
                File.ReadAllText(
                    fullPath);
        }

        var lexer =
            new Lexer(source);

        var parser =
            new Parser(
                lexer.Tokenize());

        var ast =
            parser.Parse();

        byte[] bin =
            new BytecodeCompiler()
                .CompileProject(ast);

        return LoadScript(
            Path.GetFileNameWithoutExtension(
                scriptPath),
            bin);
    }


    public void Tick(int instructionsPerSlice = 2500)
    {
        if (!_initialized)
            Start();
        TickInternal(instructionsPerSlice);
    }

    private void TickInternal(int instructionsPerSlice)
    {

        VMProcess? _p = null;
        try
        {
            //Thread.Sleep(1);
            _renderer.ProcessEvents();

            // Intercettazione Mouse Reale
            // 1. CAMPIONAMENTO CONTINUO DEL MOUSE HARDWARE
            _input.UpdateMouse();
            int mouseX = _input.MouseX;
            int mouseY = _input.MouseY;
            bool isLeftPressed = _input.LeftButton;


            if (isLeftPressed)
            {
                //Console.WriteLine($"[Drag] mouse=({mouseX},{mouseY}) leftPressed={isLeftPressed} dragged={_draggedWindow != null} resized={_resizedWindow != null} wasLeft={_wasLeftPressed}");


                // CASO 1: STIAMO GIÀ RIDIMENSIONANDO UNA FINESTRA (Massima Priorità del Mouse)
                if (_resizedWindow != null)
                {
                    lock (_globalWindows)
                    {
                        // Calcoliamo la nuova larghezza e altezza in base alla posizione del mouse
                        int newWidth = mouseX - _resizedWindow.X - 1;
                        int newHeight = mouseY - _resizedWindow.Y - 1;

                        // Dimensioni minime di sicurezza per evitare che la finestra collassi a 0 (minimo 10x3)
                        if (newWidth < 10) newWidth = 10;
                        if (newHeight < 3) newHeight = 3;

                        // Limiti massimi per non sfondare il Desktop Canvas esterno
                        if (_resizedWindow.X + newWidth + 2 > CanvasWidth) newWidth = CanvasWidth - _resizedWindow.X - 2;
                        if (_resizedWindow.Y + newHeight + 2 > CanvasHeight) newHeight = CanvasHeight - _resizedWindow.Y - 2;

                        _resizedWindow.Width = newWidth;
                        _resizedWindow.Height = newHeight;
                        _resizedWindow.ResizeBuffer(newWidth, newHeight);  // <--- AGGIUNGI
                    }
                }

                // CASO 2: STIAMO GIÀ TRASCINANDO UNA FINESTRA (Drag standard)
                else if (_draggedWindow != null)
                {
                    int newX = mouseX - _dragOffsetX; int newY = mouseY - _dragOffsetY;
                    if (newX < 0) newX = 0; if (newY < 0) newY = 0;
                    if (newX + _draggedWindow.Width + 2 > CanvasWidth) newX = CanvasWidth - _draggedWindow.Width - 2;
                    if (newY + _draggedWindow.Height + 2 > CanvasHeight) newY = CanvasHeight - _draggedWindow.Height - 2;

                    lock (_globalWindows)
                    {
                        if (_draggedWindow.IsMaximized) _draggedWindow.ToggleMaximize(CanvasWidth, CanvasHeight);
                        _draggedWindow.X = newX; _draggedWindow.Y = newY;
                    }
                }

                // CASO 3: PRIMO CLIC IN ASSOLUTO (Eseguito UNA SOLA VOLTA per pressione)
                else
                {
                    // Entra qui SOLO se nel frame precedente il mouse NON era premuto (fronte di salita)
                    if (!_wasLeftPressed)
                    {
                        VMWindow windowToClose = null; VMWindow windowToMaximize = null; VMWindow windowToFocus = null;

                        lock (_globalWindows)
                        {
                            for (int i = _globalWindows.Count - 1; i >= 0; i--)
                            {
                                var win = _globalWindows[i];
                                int clientOffsetX = win.DrawBorder ? 1 : 0;
                                int clientOffsetY = win.DrawBorder ? 1 : 0;

                                // In modalità esclusiva interagisci solo con la finestra del processo esclusivo
                                if (_exclusiveProcess != null && win.OwnerPid != _exclusiveProcess.Id)
                                    continue;

                                if (win.CanClose &&
                                    win.IsCloseButtonClick(mouseX, mouseY))
                                {
                                    windowToClose = win;
                                    break;
                                }

                                // In modalità esclusiva blocca maximize, drag e resize
                                if (_exclusiveProcess != null) continue;

                                if (win.CanMaximize && win.IsMaximizeButtonClick(mouseX, mouseY))
                                {
                                    windowToMaximize = win;
                                    break;
                                }

                                if (win.CanResize &&
                                    win.IsResizeCornerClick(mouseX, mouseY))
                                {
                                    windowToFocus = win;
                                    _resizedWindow = win;
                                    break;
                                }

                                if (win.CanMove &&
                                    win.IsTitleBarClick(mouseX, mouseY))
                                {
                                    windowToFocus = win;

                                    _draggedWindow = win;

                                    _dragOffsetX = mouseX - win.X;
                                    _dragOffsetY = mouseY - win.Y;

                                    break;
                                }

                                if (win.ContainsPoint(mouseX, mouseY))
                                {
                                    windowToFocus = win;

                                    int localX = mouseX - win.X - clientOffsetX;

                                    int localY = mouseY - win.Y - clientOffsetY;

                                    foreach (var button in win.Buttons)
                                    {
                                        if (button.Contains(
                                            localX,
                                            localY))
                                        {
                                            button.IsPressed = true;

                                            _pressedButton = button;
                                            _pressedButtonWindow = win;
                                            _desktopDirty = true;

                                            Console.WriteLine(
                                                $"BUTTON DOWN: {button.Text}");
                                        }
                                    }

                                    break;
                                }
                            }

                            if (windowToClose != null) CloseWindowAndKillProcess(windowToClose.Id);
                            else if (windowToMaximize != null) { windowToMaximize.ToggleMaximize(CanvasWidth, CanvasHeight); _globalWindows.Remove(windowToMaximize); _globalWindows.Add(windowToMaximize); }
                            else if (windowToFocus != null && windowToFocus.CanReceiveFocus)
                            {
                                _globalWindows.Remove(windowToFocus);
                                _globalWindows.Add(windowToFocus);

                                SendWindowMessage(
                                    windowToFocus.OwnerPid,
                                    WindowMessageType.WindowFocus,
                                    null,
                                    windowToFocus.Id);
                            }
                        }
                    }
                }
            }
            else
            {
                if (_pressedButton != null &&
                    _pressedButtonWindow != null)
                {
                    int clientOffsetX =
                        _pressedButtonWindow.DrawBorder ? 1 : 0;

                    int clientOffsetY =
                        _pressedButtonWindow.DrawBorder ? 1 : 0;

                    int localX =
                        mouseX -
                        _pressedButtonWindow.X -
                        clientOffsetX;

                    int localY =
                        mouseY -
                        _pressedButtonWindow.Y -
                        clientOffsetY;

                    bool validClick =
                        _pressedButton.Contains(
                            localX,
                            localY);

                    _pressedButton.IsPressed = false;

                    _desktopDirty = true;

                    if (validClick)
                    {
                        SendWindowMessage(
                            _pressedButtonWindow.OwnerPid,
                            WindowMessageType.ButtonClick,
                            _pressedButton.Id,
                            _pressedButtonWindow.Id);
                    }

                    _pressedButton = null;
                    _pressedButtonWindow = null;
                }

                // SE IL TASTO VIENE RILASCIATO, RESETTA TUTTI GLI STATI DI MOVIMENTO E RESIZE
                _draggedWindow = null;
                _resizedWindow = null;
            }

            // Salva lo stato del mouse di questo frame per usarlo nel prossimo ciclo
            _wasLeftPressed = isLeftPressed;

            // Controllo spegnimento (Esc)
            if (_input.KeyAvailable())
            {
                var keyInfo = _input.ReadKey(true);

                DispatchKeyboardEvent(keyInfo);

            }

            // Esecuzione dei processi caricati
            bool activeProcessesLeft = false;
            List<VMProcess> snapshot;
            lock (_processes) { snapshot = new List<VMProcess>(_processes); }

            long currentTick = Environment.TickCount64;

            // Controlla se il processo in attesa di KernelExclusive ha già creato la sua finestra
            if (_pendingExclusivePid != -1 && _exclusiveProcess == null)
            {
                VMWindow pendingWindow;
                lock (_globalWindows)
                {
                    pendingWindow = _globalWindows.FirstOrDefault(w => w.OwnerPid == _pendingExclusivePid);
                }

                if (pendingWindow != null)
                {
                    // La finestra è comparsa: attiva subito la modalità esclusiva
                    var pendingProc = snapshot.FirstOrDefault(p => p.Id == _pendingExclusivePid);
                    if (pendingProc != null)
                    {
                        _pendingExclusivePid = -1;
                        ActivateExclusiveProcess(pendingProc);
                        LogKernelMessage(
                            $"[KERNEL] KernelExclusive attivo (PID {pendingProc.Id}). Premi F2 per uscire.");
                    }
                }
            }

            foreach (var p in snapshot)
            {
                _p = p;

                if (p.State == ProcessState.Terminated)
                    continue;

                //
                // CONSEGNA SEMPRE I MESSAGGI
                // ANCHE SE IL PROCESSO È IN SLEEP
                //
                DispatchPendingMessages(p);

                DispatchWindowMessages(p);

                //
                // GESTIONE SLEEP
                //
                if (p.State == ProcessState.Suspended)
                {
                    if (currentTick >= p.WakeUpTick)
                    {
                        p.State = ProcessState.Ready;
                    }
                    else
                    {
                        activeProcessesLeft = true;

                        // Se siamo ancora in sleep,
                        // non eseguire il timeslice.
                        continue;
                    }
                }

                activeProcessesLeft = true;

                p.State = ProcessState.Running;

                ExecuteTimeSlice(
                    p,
                    instructionsPerSlice);

                if (p.State == ProcessState.Running)
                    p.State = ProcessState.Ready;
            }

            lock (_processes)
            {
                // Se il processo esclusivo è terminato, esci automaticamente dalla modalità esclusiva
                if (_exclusiveProcess != null &&
                    _exclusiveProcess.State == ProcessState.Terminated)
                {
                    DeactivateExclusiveProcess();
                    LogKernelMessage("[KERNEL] Processo esclusivo terminato. Modalità normale ripristinata.");
                }

                // Se il processo in attesa è terminato prima di creare la finestra, annulla
                if (_pendingExclusivePid != -1)
                {
                    var pendingProc = _processes.FirstOrDefault(p => p.Id == _pendingExclusivePid);
                    if (pendingProc == null || pendingProc.State == ProcessState.Terminated)
                    {
                        _pendingExclusivePid = -1;
                        LogKernelMessage("[KERNEL] Processo KernelExclusive terminato prima di creare la finestra.");
                    }
                }

                _processes.RemoveAll(
                    p => p.State == ProcessState.Terminated
                );
            }

            // Render automatico
            FlushDesktopToConsole();
        }
        catch (Exception ex)
        {
            Console.WriteLine("=================================");
            Console.WriteLine(ex);
            Console.WriteLine("PID=" + (_p?.Id ?? -1));
            Console.WriteLine("PROCESS=" + (_p?.Name ?? "NULL"));
            Console.WriteLine("=================================");

            if (_p != null)
                _p.State = ProcessState.Terminated;

            throw;
        }
    }

    private void DispatchWindowMessages(VMProcess p)
    {
        if (!p.MethodTable.TryGetValue(
            "OnWindowMessage",
            out var methodInfo))
            return;

        if (!p.TryDequeueWindowMessage(
            out var msg))
            return;

        p.CallStack.Push(
            new ActivationFrame(
                p.PC,
                p.Locals,
                p.SP
            )
        );

        var locals = new object[1024];

        locals[0] = msg!.SenderWindowId;
        locals[1] = (int)msg.Type;
        locals[2] = msg.Payload;

        p.Locals = locals;

        p.PC = methodInfo.Address;

        // Se il processo era addormentato,
        // lo risvegliamo immediatamente
        if (p.State == ProcessState.Suspended)
        {
            p.State = ProcessState.Ready;
        }
    }

    private void InvokeWindowMessageHandler(
    VMProcess process,
    WindowMessage msg)
    {
        Console.WriteLine(
            $"[GUI] PID={process.Id} TYPE={msg.Type}");
    }
    public void SendWindowMessage(
    int processId,
    WindowMessageType type,
    object? payload = null,
    int senderWindowId = 0)
    {
        lock (_processes)
        {
            var process =
                _processes.FirstOrDefault(
                    p => p.Id == processId);

            if (process == null)
                return;

            process.EnqueueWindowMessage(
                new WindowMessage
                {
                    SenderWindowId = senderWindowId,
                    TargetProcessId = processId,
                    Type = type,
                    Payload = payload
                });
        }
    }
    public void Stop()
    {
        _kernelWatcher?.Dispose();
    }

    private void ActivateExclusiveProcess(VMProcess process)
    {
        _exclusiveProcess = process;

        VMWindow? target = null;

        lock (_globalWindows)
        {
            target = _globalWindows.FirstOrDefault(w => w.OwnerPid == process.Id);
        }

        if (target == null)
        {
            _exclusiveProcess = null;
            LogKernelMessage("[KERNEL] Nessuna finestra trovata per il processo — riprova tra un momento.");
            return;
        }

        target.X = 0;
        target.Y = 0;
        target.Width = CanvasWidth - 2;
        target.Height = CanvasHeight - 2;
        target.ResizeBuffer(target.Width, target.Height);

        target.Layer = WindowLayerType.KernelExclusive;

        // Porta la finestra in cima alla lista così il loop mouse la trova per prima
        _globalWindows.Remove(target);
        _globalWindows.Add(target);

        _compositor.ExclusiveWindow = target;
    }
    private void DeactivateExclusiveProcess()
    {
        // Ripristina il layer della finestra esclusiva prima di rilasciarla
        if (_compositor.ExclusiveWindow != null)
            _compositor.ExclusiveWindow.Layer = WindowLayerType.Normal;

        _exclusiveProcess = null;
        _compositor.ExclusiveWindow = null;
    }
    public int GetProcessCount()
    {
        lock (_processes)
            return _processes.Count;
    }
    public VMProcess GetProcess(int index)
    {
        lock (_processes)
        {
            if (index < 0 || index >= _processes.Count)
                return null;

            return _processes[index];
        }
    }
    public bool KillProcess(int pid)
    {
        lock (_processes)
        {
            var proc = _processes.FirstOrDefault(x => x.PID == pid);

            if (proc == null)
                return false;

            proc.State = ProcessState.Terminated;

            return true;
        }
    }
    public void CloseWindowAndKillProcess(int windowId)
    {
        lock (_globalWindows)
        {
            var targetWin = _globalWindows.Find(w => w.Id == windowId);
            if (targetWin == null) return;
            int ownerPid = targetWin.OwnerPid;

            // Se è la finestra esclusiva, deactivate prima di rimuoverla
            // così il compositor non tiene un riferimento orfano
            if (_exclusiveProcess != null && _exclusiveProcess.Id == ownerPid)
                DeactivateExclusiveProcess();

            _globalWindows.Remove(targetWin);

            _desktopDirty = true;

            lock (_processes)
            {
                var process = _processes.Find(
                    p => p.Id == ownerPid);

                if (process != null)
                {
                    process.State =
                        ProcessState.Terminated;

                    _desktopDirty = true;

                    LogKernelMessage(
                        $"[OS KERNEL] Task '{process.Name}' (PID: {process.Id}) terminato.");
                }
            }
        }
    }
    // Aggiorna il metodo di stampa per iniettare i codici colore ANSI alla console
    private DateTime _lastRender = DateTime.MinValue;
    private const int MaxFps = 60;
    private void FlushDesktopToConsole()
    {

        if (!_desktopDirty)
            return;

        double targetFrameMs = 1000.0 / MaxFps;

        if ((DateTime.Now - _lastRender).TotalMilliseconds < targetFrameMs)
            return;

        var swCompose = Stopwatch.StartNew();

        lock (_globalWindows)
        {
            _compositor.Compose(_globalWindows);
        }

        swCompose.Stop();

        if (swCompose.ElapsedMilliseconds > 10)
        {
            Console.WriteLine(
                $"COMPOSE = {swCompose.ElapsedMilliseconds} ms");
        }

        //
        var swRender = Stopwatch.StartNew();

        _renderer.Render(
            _compositor.Canvas,
            CanvasWidth,
            CanvasHeight,
            _compositor.DirtyRects);

        swRender.Stop();

        if (swRender.ElapsedMilliseconds > 10)
        {
            Console.WriteLine(
                $"RENDERER = {swRender.ElapsedMilliseconds} ms");
        }

        _lastRender = DateTime.Now;
        _desktopDirty = false;
    }
    private void InitializeKernelTaskWatcher()
    {
        string watchPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tasks");

        // Se la cartella non esiste sul disco, il Kernel la crea automaticamente
        if (!Directory.Exists(watchPath))
        {
            Directory.CreateDirectory(watchPath);
        }

        _kernelWatcher = new FileSystemWatcher(watchPath, "*.eng");

        // Colleghiamo l'evento di creazione file alla funzione del Kernel
        _kernelWatcher.Created += (sender, e) =>
        {
            // Piccolo delay hardware per essere sicuri che il file sia stato interamente scritto su disco
            Thread.Sleep(100);
            try
            {
                var script = File.ReadAllText(e.FullPath);
                var lexer = new Lexer(script);

                var tokens = lexer.Tokenize();

                var parser = new Parser(tokens);

                try
                {
                    var ast =
                        new Parser(
                            new Lexer(script).Tokenize())
                        .Parse();

                    byte[] bin = new BytecodeCompiler().CompileProject(ast);

                    var newProcess = CreateProcessFromBytes("test", bin);
                    lock (_processes)
                    {
                        _processes.Add(newProcess);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }
            }
            catch (Exception ex)
            {
                LogKernelMessage($"[OS ERRORE] Hot-load fallito per {e.Name}: {ex.Message}");
            }
        };

        _kernelWatcher.EnableRaisingEvents = true;
    }
    public int LoadScript(string name, byte[] binaryFile)
    {
        var process = CreateProcessFromBytes(name, binaryFile);
        lock (_processes) { _processes.Add(process); }

        Console.WriteLine($"PROCESS CREATED: {name}");
        return process.Id;
    }
    private VMProcess CreateProcessFromBytes(string name, byte[] binaryFile)
    {
        using var stream = new MemoryStream(binaryFile);
        using var bReader = new BinaryReader(stream);

        // Legge i 4 byte dell'header anziché i char
        byte[] magic = bReader.ReadBytes(4);

        // Validazione millimetrica dei byte: 'E' 'N' 'I' 'G'
        if (magic[0] != 0x45 || magic[1] != 0x4E || magic[2] != 0x49 || magic[3] != 0x47)
        {
            throw new Exception("Magic number non valido: il file non è un binario Enigma valido.");
        }

        ushort version = bReader.ReadUInt16();
        // NUOVO: Legge il flag dal binario!
        bool isService = bReader.ReadByte() == 1;

        int entryPoint = bReader.ReadInt32();

        ushort methodCount = bReader.ReadUInt16();
        var methodTable = new Dictionary<string, (int, byte)>();
        for (int i = 0; i < methodCount; i++) methodTable[bReader.ReadString()] = (bReader.ReadInt32(), bReader.ReadByte());

        ushort constCount = bReader.ReadUInt16();
        object[] constantPool = new object[constCount];
        for (int i = 0; i < constCount; i++)
        {
            ConstantType type = (ConstantType)bReader.ReadByte();
            constantPool[i] = type switch { ConstantType.Integer => bReader.ReadInt32(), ConstantType.String => bReader.ReadString(), _ => 0 };
        }

        int codeLength = bReader.ReadInt32();
        byte[] code = bReader.ReadBytes(codeLength);

        int nextId;
        lock (_processes) { nextId = _nextProcessId++; }
        //return new VMProcess(nextId, name, code, constantPool, methodTable, 0, isService);
        return new VMProcess(nextId, name, code, constantPool, methodTable, entryPoint, isService);
    }
    private void LogKernelMessage(string message)
    {
        if (_isWeb)
        {
            System.Diagnostics.Debug.WriteLine(message);
            return;
        }

        Console.SetCursorPosition(0, 24);
        Console.Write(new string(' ', Console.WindowWidth));
        Console.SetCursorPosition(0, 24);
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.Write(message);
        Console.ResetColor();
    }
    public void RunAll(int instructionsPerSlice = 10)
    {

    }
    private void DispatchPendingMessages(VMProcess p)
    {
        if (!p.MethodTable.TryGetValue(
            "OnSysMessage",
            out var methodInfo))
            return;

        lock (p.Inbox)
        {
            if (p.Inbox.Count == 0)
                return;

            var msg = p.Inbox.Dequeue();

            p.CallStack.Push(
                new ActivationFrame(
                    p.PC,
                    p.Locals,
                    p.SP
                )
            );

            var locals = new object[1024];

            locals[0] = msg.SenderPid;
            locals[1] = msg.MsgType;
            locals[2] = msg.Payload;

            p.Locals = locals;

            p.PC = methodInfo.Address;
        }
    }

    private void BroadcastSystemMessage(SysMessage msg)
    {
        List<VMProcess> snapshot;

        lock (_processes)
        {
            snapshot = new List<VMProcess>(_processes);
        }

        foreach (var targetProc in snapshot)
        {
            lock (targetProc.Inbox)
            {
                targetProc.Inbox.Enqueue(msg);
            }

            if (targetProc.State == ProcessState.Suspended)
            {
                targetProc.State = ProcessState.Ready;
            }
        }
    }
    private void DispatchKeyboardEvent(ConsoleKeyInfo keyInfo)
    {
        VMProcess target = null;

        if (_exclusiveProcess != null)
        {
            target = _exclusiveProcess;
        }
        else
        {
            lock (_globalWindows)
            {
                if (_globalWindows.Count > 0)
                {
                    int pid = _globalWindows[^1].OwnerPid;

                    lock (_processes)
                    {
                        target = _processes.FirstOrDefault(p => p.Id == pid);
                    }
                }
            }
        }

        if (target == null)
            return;

        lock (target.Inbox)
        {
            target.Inbox.Enqueue(
                new SysMessage(
                    0,
                    SystemMessages.KeyDown,
                    new KeyMessage(
                        keyInfo.Key,
                        keyInfo.KeyChar)));
        }
    }
    private void ExecuteTimeSlice(VMProcess p, int sliceSize)
    {
        int instructionsExecuted = 0;

        while (instructionsExecuted < sliceSize && p.PC < p.Code.Length)
        {
            OpCode op = (OpCode)p.Code[p.PC++];
            instructionsExecuted++;

            switch (op)
            {
                case OpCode.SysCall:
                    {
                        SysCall sysCall =
                            (SysCall)p.Code[p.PC++];

                        switch (sysCall)
                        {
                            //
                            // SysCall.GetProcessCount()
                            //
                            case SysCall.GetProcessCount:
                                {
                                    p.Stack[p.SP++] =
                                        GetProcessCount();

                                    break;
                                }

                            //
                            case SysCall.GetProcessPID:
                                {
                                    int index =
                                        Convert.ToInt32(
                                            p.Stack[--p.SP]);

                                    var proc = GetProcess(index);

                                    p.Stack[p.SP++] =
                                        proc != null
                                            ? proc.PID
                                            : -1;

                                    break;
                                }
                            case SysCall.SetDesktop:
                                {
                                    int winId =
                                        Convert.ToInt32(
                                            p.Stack[--p.SP]);

                                    lock (_globalWindows)
                                    {
                                        var win =
                                            _globalWindows.FirstOrDefault(
                                                w => w.Id == winId);

                                        if (win != null)
                                        {
                                            win.Layer =
                                                WindowLayerType.Desktop;

                                            win.DrawBorder = false;

                                            win.CanMove = false;

                                            win.CanResize = false;

                                            win.CanClose = false;

                                            win.CanMaximize = false;

                                            win.CanReceiveFocus = false;
                                        }
                                    }

                                    break;
                                }
                            //
                            // SysCall.GetProcessName(index)
                            //
                            case SysCall.GetProcessName:
                                {
                                    int index =
                                        Convert.ToInt32(
                                            p.Stack[--p.SP]);

                                    var proc = GetProcess(index);

                                    p.Stack[p.SP++] =
                                        proc != null
                                            ? proc.Name
                                            : "";

                                    break;
                                }

                            //
                            // SysCall.GetProcessState(index)
                            //
                            case SysCall.GetProcessState:
                                {
                                    int index =
                                        Convert.ToInt32(
                                            p.Stack[--p.SP]);

                                    var proc = GetProcess(index);

                                    p.Stack[p.SP++] =
                                        proc != null
                                            ? proc.State.ToString()
                                            : "UNKNOWN";

                                    break;
                                }

                            //
                            // SysCall.KillProcess(pid)
                            //
                            case SysCall.KillProcess:
                                {
                                    int pid =
                                        Convert.ToInt32(
                                            p.Stack[--p.SP]);

                                    bool ok =
                                        KillProcess(pid);

                                    p.Stack[p.SP++] =
                                        ok ? 1 : 0;

                                    break;
                                }

                            default:
                                throw new Exception(
                                    $"PID {p.Id} SysCall sconosciuta: {sysCall}");
                        }

                        break;
                    }
                case OpCode.StoreGlobal:
                    {
                        ushort idx = BitConverter.ToUInt16(p.Code, p.PC);
                        p.PC += 2;

                        p.Globals[idx] = p.Stack[--p.SP];
                        break;
                    }

                case OpCode.ClearScreen:
                    {
                        string fill =
                            p.Stack[--p.SP]?.ToString() ?? " ";

                        char ch =
                            fill.Length > 0
                                ? fill[0]
                                : ' ';

                        lock (_globalWindows)
                        {
                            // Cerca tutte le finestre del processo
                            foreach (var screen in _globalWindows)
                            {
                                if (screen.OwnerPid != p.Id)
                                    continue;

                                // Pulisce il buffer interno
                                for (int y = 0; y < screen.Height; y++)
                                {
                                    for (int x = 0; x < screen.Width; x++)
                                    {
                                        screen.Write(
                                            x,
                                            y,
                                            ch.ToString()
                                        );
                                    }
                                }
                            }
                        }

                        break;
                    }

                case OpCode.LoadGlobal:
                    {
                        ushort idx = BitConverter.ToUInt16(p.Code, p.PC);
                        p.PC += 2;

                        p.Stack[p.SP++] = p.Globals[idx];
                        break;
                    }

                case OpCode.SysBroadcast:
                    {
                        // Preleva i parametri estratti dallo stack del mittente
                        int msgType = (int)p.Stack[--p.SP];
                        object payload = p.Stack[--p.SP];

                        // Crea il pacchetto del messaggio strutturato
                        var message = new SysMessage(p.Id, msgType, payload);

                        // Chiamata globale del Kernel per distribuirlo a tutti gli altri processi
                        BroadcastSystemMessage(message);
                        break;
                    }
                case OpCode.Spawn:
                    {
                        string scriptPath =
                            p.Stack[--p.SP]
                                ?.ToString()
                            ?? "";

                        _ = Task.Run( async () =>
                            {
                                try
                                {
                                    int pid =
                                        await LoadEngScriptAsync(
                                            scriptPath);

                                    Console.WriteLine(
                                        $"[SPAWN] {scriptPath} PID={pid}");
                                }
                                catch (Exception ex)
                                {
                                    Console.WriteLine(
                                        $"[SPAWN ERROR] {scriptPath}: {ex.Message}");
                                }
                            });

                        break;
                    }
                // All'interno dello switch (op) del metodo ExecuteTimeSlice in SchedulerVM.cs

                case OpCode.ScreenCreate:
                    {
                        int height = (int)p.Stack[--p.SP];
                        int width = (int)p.Stack[--p.SP];
                        int y = (int)p.Stack[--p.SP];
                        int x = (int)p.Stack[--p.SP];

                        int winId;
                        lock (_globalWindows)
                        {
                            winId = _nextWindowId++;
                            var newWindow = new VMWindow(
                                winId,
                                p.Id,
                                x,
                                y,
                                width,
                                height);

                            newWindow.OwnerProcess = p;

                            newWindow.SavePreviousBounds();

                            _globalWindows.Add(newWindow);
                        }

                        p.Stack[p.SP++] = winId; // Lascia l'ID sullo stack
                        break;
                    }

                case OpCode.ButtonCreate:
                    {
                        Console.WriteLine("BUTTON OPCODE");

                        string text = (string)p.Stack[--p.SP];

                        int y =
                            Convert.ToInt32(
                                p.Stack[--p.SP]);

                        int x =
                            Convert.ToInt32(
                                p.Stack[--p.SP]);

                        int winId =
                            Convert.ToInt32(
                                p.Stack[--p.SP]);

                        lock (_globalWindows)
                        {
                            var window =
                                _globalWindows.FirstOrDefault(
                                    w => w.Id == winId);

                            if (window != null)
                            {
                                int buttonId =
                                    window.AddButton(
                                        x,
                                        y,
                                        text);

                                p.Stack[p.SP++] =
                                    buttonId;

                                Console.WriteLine(
                                    $"BUTTON CREATED: {text}");
                            }
                            else
                            {
                                p.Stack[p.SP++] = -1;

                                Console.WriteLine(
                                    $"WINDOW {winId} NOT FOUND");
                            }
                        }

                        break;
                    }

                // =================================================================
                // CORREZIONE DEFINITIVA PER Caratteri Speciali, Bordi e Titoli UTF-8
                // =================================================================

                case OpCode.ScreenWrite: // 0xA1
                    {
                        // Recupera gli argoments dallo stack della VM
                        object val = p.Stack[--p.SP];  // Il testo o numero da scrivere
                        int targetY = Convert.ToInt32(p.Stack[--p.SP]);
                        int targetX = Convert.ToInt32(p.Stack[--p.SP]);
                        int winHandle = Convert.ToInt32(p.Stack[--p.SP]);

                        // Cerchiamo la finestra usando la lista globale. 
                        // Se 'Handle' dà errore, cerchiamo per 'Id' che è il nome standard in Enigma
                        var window = _globalWindows.Find(w => w.Id == winHandle);
                        if (window != null)
                        {
                            // Convertiamo l'intero blocco in stringa nativa UTF-16 di C#
                            string stringaCorretta = val?.ToString() ?? "";

                            // Scriviamo carattere per carattere della stringa sana
                            for (int i = 0; i < stringaCorretta.Length; i++)
                            {
                                int localX = targetX + i;
                                int localY = targetY;

                                // Controllo dei confini della finestra usando le sue proprietà pubbliche
                                if (localX >= 0 && localX < window.Width && localY >= 0 && localY < window.Height)
                                {
                                    // Usiamo il metodo di scrittura nativo della finestra (solitamente Write o PutChar),
                                    // oppure se la finestra espone direttamente un indicizzatore si usa window[x, y]
                                    window.Write(localX, localY, stringaCorretta[i].ToString());
                                }
                            }
                            _desktopDirty = true;
                        }
                        break;
                    }

                case OpCode.ScreenColor:
                    {
                        object colorObj = p.Stack[--p.SP];
                        int winHandle = Convert.ToInt32(p.Stack[--p.SP]);
                        lock (_globalWindows)
                        {
                            var win = _globalWindows.Find(w => w.Id == winHandle && w.OwnerPid == p.Id);
                            if (win != null)
                            {
                                win.BackgroundColor = AnsiToEnigmaColor(colorObj.ToString());
                                _desktopDirty = true;
                            }
                        }
                        break;
                    }

                case OpCode.ScreenSetTitle:
                    {
                        string newTitle = p.Stack[--p.SP].ToString();
                        int winHandle = (int)p.Stack[--p.SP];

                        lock (_globalWindows)
                        {
                            var targetWin = _globalWindows.Find(w => w.Id == winHandle && w.OwnerPid == p.Id);

                            // PROTEZIONE BG SERVICE
                            if (targetWin != null) targetWin.Title = newTitle;
                        }
                        break;
                    }


                case OpCode.ScreenFlush:
                    {
                        // Esegue il compositing delle finestre e pulisce lo schermo reale
                        FlushDesktopToConsole();
                        break;
                    }

                case OpCode.Mod:
                    {
                        int b = (int)p.Stack[--p.SP];
                        int a = (int)p.Stack[--p.SP];
                        p.Stack[p.SP++] = a % b;
                        break;
                    }

                case OpCode.Sleep:
                    {
                        int milliseconds = (int)p.Stack[--p.SP];

                        // Assegna il tick hardware futuro in cui svegliarsi
                        p.WakeUpTick = Environment.TickCount64 + milliseconds;
                        p.State = ProcessState.Suspended;
                        return;
                    }

                case OpCode.Halt:
                    p.State = ProcessState.Terminated;
                    Console.WriteLine($"[Processo] '{p.Name}' (PID: {p.Id}) ha terminato l'esecuzione regolarmente.");
                    return;

                case OpCode.LoadConst:
                    ushort cIdx = BitConverter.ToUInt16(p.Code, p.PC); p.PC += 2;
                    p.Stack[p.SP++] = p.ConstantPool[cIdx];
                    break;

                case OpCode.StoreLocal:
                    ushort sLocIdx = BitConverter.ToUInt16(p.Code, p.PC); p.PC += 2;
                    p.Locals[sLocIdx] = p.Stack[--p.SP];
                    break;

                case OpCode.LoadLocal:
                    ushort lLocIdx = BitConverter.ToUInt16(p.Code, p.PC); p.PC += 2;
                    p.Stack[p.SP++] = p.Locals[lLocIdx];
                    break;

                case OpCode.Add:
                    {
                        object b = p.Stack[--p.SP];
                        object a = p.Stack[--p.SP];

                        if (a is string || b is string || a == null || b == null)
                        {
                            string sa = a?.ToString() ?? "";
                            string sb = b?.ToString() ?? "";

                            p.Stack[p.SP++] = sa + sb;
                        }
                        else
                        {
                            p.Stack[p.SP++] =
                                Convert.ToInt32(a) +
                                Convert.ToInt32(b);
                        }
                        break;
                    }

                case OpCode.Sub:
                    {
                        int b = (int)p.Stack[--p.SP];
                        int a = (int)p.Stack[--p.SP];
                        p.Stack[p.SP++] = a - b;
                        break;
                    }

                case OpCode.Jump:
                    {
                        // Legge l'indirizzo di destinazione (4 byte) e sposta direttamente il Program Counter lì
                        p.PC = BitConverter.ToInt32(p.Code, p.PC);
                        break;
                    }

                case OpCode.JumpIfFalse:
                    {
                        // 1. Legge l'indirizzo di destinazione (4 byte) e AVANZA il PC di 4 byte
                        int targetAddress = BitConverter.ToInt32(p.Code, p.PC);
                        p.PC += 4;

                        // 2. Estrae il risultato della condizione (1 o 0) dallo stack
                        int condition = (int)p.Stack[--p.SP];

                        // 3. Se la condizione è FALSA (0), salta all'indirizzo di uscita del ciclo
                        if (condition == 0)
                        {
                            p.PC = targetAddress;
                        }
                        break;
                    }


                case OpCode.Print:
                    // Coloriamo l'output in base al PID per vedere l'alternanza visiva a console
                    Console.ForegroundColor = (ConsoleColor)((p.Id % 6) + 10);
                    Console.WriteLine($"[{p.Name}]: {p.Stack[--p.SP]}");
                    Console.ResetColor();
                    break;
                // All'interno di SchedulerVM.cs -> ExecuteTimeSlice -> switch (op)

                case OpCode.CompareEq:
                    {
                        object b = p.Stack[--p.SP];
                        object a = p.Stack[--p.SP];
                        p.Stack[p.SP++] = Equals(a, b) ? 1 : 0;
                        break;
                    }

                case OpCode.CompareGt:
                    {
                        int b = (int)p.Stack[--p.SP];
                        int a = (int)p.Stack[--p.SP];
                        p.Stack[p.SP++] = a > b ? 1 : 0;
                        break;
                    }

                case OpCode.CompareLt:
                    {
                        int b = (int)p.Stack[--p.SP];
                        int a = (int)p.Stack[--p.SP];
                        p.Stack[p.SP++] = a < b ? 1 : 0;
                        break;
                    }
                // All'interno dello switch (op) di SchedulerVM.cs
                case OpCode.Call:
                    {
                        // Legge i 2 byte dell'indice della stringa contenente il nome della funzione
                        ushort nameConstIdx = BitConverter.ToUInt16(p.Code, p.PC);
                        p.PC += 2;

                        string targetFuncName = (string)p.ConstantPool[nameConstIdx];

                        // Cerca la funzione nella Method Table strutturata del processo
                        if (!p.MethodTable.TryGetValue(targetFuncName, out var targetFunc))
                        {
                            throw new Exception($"[PID {p.Id}] Errore di Runtime: Funzione '{targetFuncName}' non trovata.");
                        }

                        int targetAddress = targetFunc.Address;
                        byte argCount = targetFunc.ParamCount;

                        object[] newLocals = new object[1024];

                        if (p.SP < argCount)
                        {
                            throw new Exception($"[PID {p.Id}] Errore Stack Underflow: Invocata '{targetFuncName}' con {argCount} argomenti, ma lo stack contiene solo {p.SP} elementi.");
                        }

                        // Estrae i parametri
                        for (int i = argCount - 1; i >= 0; i--)
                        {
                            newLocals[i] = p.Stack[--p.SP];
                        }

                        // Salva il record di attivazione
                        var frame = new ActivationFrame(p.PC, p.Locals, p.SP);
                        p.CallStack.Push(frame);

                        // Salta all'indirizzo isolato della funzione
                        p.Locals = newLocals;
                        p.PC = targetAddress;
                        break;
                    }



                case OpCode.Pop:
                    {
                        if (p.SP > 0) p.SP--; // Rimuove l'elemento in cima allo stack senza leggerlo
                        break;
                    }
                case OpCode.Mul:
                    {
                        int b = (int)p.Stack[--p.SP];
                        int a = (int)p.Stack[--p.SP];
                        p.Stack[p.SP++] = a * b;
                        break;
                    }

                case OpCode.Div:
                    {
                        int b = (int)p.Stack[--p.SP];
                        int a = (int)p.Stack[--p.SP];
                        if (b == 0) throw new DivideByZeroException($"[PID {p.Id}] Errore di Runtime: Divisione per zero.");
                        p.Stack[p.SP++] = a / b;
                        break;
                    }
                case OpCode.Return:
                    {
                        object returnValue =
                            p.SP > 0
                                ? p.Stack[p.SP - 1]
                                : 0;

                        //
                        // Fine programma
                        //
                        if (p.CallStack.Count == 0)
                        {
                            p.State = ProcessState.Terminated;
                            return;
                        }

                        //
                        // Ripristina frame chiamante
                        //
                        var oldFrame = p.CallStack.Pop();

                        p.PC = oldFrame.ReturnAddress;
                        p.Locals = oldFrame.Locals;
                        p.SP = oldFrame.SavedSP;

                        //
                        // Rimetti il valore di ritorno sullo stack
                        //
                        p.Stack[p.SP++] = returnValue;

                        break;
                    }

                default:
                    throw new Exception($"PID {p.Id} Errore: OpCode sconosciuto {op}");
            }
        }
    }

    //private async Task<int> LoadEngScriptAsync(
    //string scriptPath)
    //{
    //    string source;

    //    if (_isWeb)
    //    {
    //        if (_httpClient == null)
    //            throw new Exception(
    //                "HttpClient non configurato.");

    //        source =
    //            await _httpClient.GetStringAsync(
    //                scriptPath);
    //    }
    //    else
    //    {
    //        string fullPath =
    //            Path.Combine(
    //                AppDomain.CurrentDomain.BaseDirectory,
    //                scriptPath);

    //        if (!File.Exists(fullPath))
    //            throw new FileNotFoundException(
    //                fullPath);

    //        source =
    //            File.ReadAllText(
    //                fullPath);
    //    }

    //    var lexer =
    //        new Lexer(source);

    //    var parser =
    //        new Parser(
    //            lexer.Tokenize());

    //    var ast =
    //        parser.Parse();

    //    byte[] bin =
    //        new BytecodeCompiler()
    //            .CompileProject(ast);

    //    return LoadScript(
    //        Path.GetFileNameWithoutExtension(
    //            scriptPath),
    //        bin);
    //}

    private EnigmaColor AnsiToEnigmaColor(string code)
    {
        return code switch
        {
            "0" or "" => new EnigmaColor(0, 0, 0),        // nero
            "1" => new EnigmaColor(128, 0, 0),            // rosso scuro
            "2" => new EnigmaColor(0, 128, 0),            // verde
            "3" => new EnigmaColor(128, 128, 0),          // giallo/oliva
            "4" => new EnigmaColor(0, 0, 128),            // blu scuro
            "5" => new EnigmaColor(128, 0, 128),          // viola
            "6" => new EnigmaColor(0, 128, 128),          // ciano
            "7" => new EnigmaColor(192, 192, 192),        // grigio chiaro
                                                          // Colori brillanti (90-97)
            "90" => new EnigmaColor(128, 128, 128),
            "91" => new EnigmaColor(255, 0, 0),
            "92" => new EnigmaColor(0, 255, 0),
            "93" => new EnigmaColor(255, 255, 0),
            "94" => new EnigmaColor(0, 0, 255),
            "95" => new EnigmaColor(255, 0, 255),
            "96" => new EnigmaColor(0, 255, 255),
            "97" => new EnigmaColor(255, 255, 255),
            _ => new EnigmaColor(0, 0, 0)
        };
    }
}
