using Enigma.Compiler;
using Enigma.Platform;
using Enigma.Runtime;
using Enigma.Web.Input;
using Enigma.Web.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Diagnostics;
using System.Text;

namespace Enigma.Web.Pages
{

    public partial class Home
    {
        private long _ticks;
        private Stopwatch _sw = new();
        private double _tps;

        private SchedulerVM? _vm;
        private System.Threading.Timer? _timer;
        private bool _initialized;
        private DotNetObjectReference<Home>? _objRef;

        [Inject]
        public HttpClient Http { get; set; } = default!;
        /// <summary>
        /// Inizializza la VM, carica alcuni script di esempio, avvia la VM e imposta un timer per eseguire il tick della VM ogni 16ms (circa 60 FPS)
        /// </summary>
        /// <returns></returns>
        protected override async Task OnInitializedAsync()
        {
            _vm = new SchedulerVM(
                new DummyRenderer(),
                new BrowserInput(JS), Http, true);

            /**************************************************************/
            #region Script di esempio
            //string scriptTimer =
            //    "let win = screen(2, 2, 20, 4); colorScreen(win, 6); titleScreen(win, \"Timer\"); let s = 1; while(1) { writeScreen(win, 1, 1, \"CONTO\"); writeScreen(win, 1, 2, \"Sec:\"); writeScreen(win, 6, 2, s); flushScreen(); sleep 100; s++; }";

            //string scriptLog =
            //    "let display = screen(26, 2, 25, 4); colorScreen(display, 2); titleScreen(display, \"Log\"); let l = 1; while(1) { writeScreen(display, 1, 1, \"NOTIFICHE\"); writeScreen(display, 1, 2, \"Loop:\"); writeScreen(display, 7, 2, l); titleScreen(display, \"TEST \"+ l); flushScreen(); sleep 300; l++; }";

            //string scriptControl =
            //    "let ctrl = screen(15, 10, 30, 4); colorScreen(ctrl, 3); titleScreen(ctrl, \"Kernel Control\"); while(1) { writeScreen(ctrl, 1, 1, \"EnigmaOS Kernel v1.0\"); writeScreen(ctrl, 1, 2, \"Stato: IN ESECUZIONE\"); flushScreen(); sleep 1000; }";

            //byte[] bin1 =
            //    new BytecodeCompiler()
            //    .CompileProject(
            //        new Parser(
            //            new Lexer(scriptTimer)
            //            .Tokenize())
            //        .Parse());

            //byte[] bin2 =
            //    new BytecodeCompiler()
            //    .CompileProject(
            //        new Parser(
            //            new Lexer(scriptLog)
            //            .Tokenize())
            //        .Parse());

            //byte[] bin3 =
            //    new BytecodeCompiler()
            //    .CompileProject(
            //        new Parser(
            //            new Lexer(scriptControl)
            //            .Tokenize())
            //        .Parse());

            //_vm.LoadScript("Timer_Worker", bin1);
            //_vm.LoadScript("Log_Worker", bin2);
            //_vm.LoadScript("Kernel_Worker", bin3);
            #endregion
            /**************************************************************/

            _vm.Start();
            _sw.Start();

            _timer = new System.Threading.Timer(
                _ =>
                {
                    var swTick = Stopwatch.StartNew();

                    _vm.Tick();

                    swTick.Stop();

                    if ((_ticks % 60) == 0)
                    {
                        Console.WriteLine($"VM Tick = {swTick.ElapsedMilliseconds} ms");
                    }

                    InvokeAsync(async () =>
                    {
                        var frame = BuildFrame();

                        await JS.InvokeVoidAsync(
                            "enigma.renderText",
                            frame);
                        _ticks++;
                    });
                },
                null,
                0,
                16);
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                _objRef = DotNetObjectReference.Create(this);

                await JS.InvokeVoidAsync(
                    "enigma.init",
                    "enigmaCanvas",
                    _objRef);

                await JS.InvokeVoidAsync(
                    "enigma.drawTest");

                _initialized = true;
            }
        }

        [JSInvokable]
        public void OpenSourceFile(
            string fileName,
            string source)
        {
            try
            {
                var ast =
                    new Parser(
                        new Lexer(source)
                            .Tokenize())
                    .Parse();

                byte[] bin = new BytecodeCompiler().CompileProject(ast);

                _vm.LoadScript(
                    Path.GetFileNameWithoutExtension(fileName),
                    bin);

            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"Errore compilazione: {ex.Message}");
            }
        }
        [JSInvokable]
        public void KeyDown(
            string key,
            bool ctrl,
            bool alt,
            bool shift)
        {
            if (key == "F1")
            {
                BrowserKeyboard.Enqueue(
                    new ConsoleKeyInfo(
                        '\0',
                        ConsoleKey.F1,
                        shift,
                        alt,
                        ctrl));
            }

            if (key == "F2")
            {
                BrowserKeyboard.Enqueue(
                    new ConsoleKeyInfo(
                        '\0',
                        ConsoleKey.F2,
                        shift,
                        alt,
                        ctrl));
            }
        }
        /// <summary>
        /// Costruisce un frame da inviare al client, estraendo i dati dal canvas del VM e convertendoli in un array di BrowserCell che rappresenta i caratteri e i colori da visualizzare
        /// </summary>
        /// <returns></returns>
        private string BuildFrame()
        {
            var canvas = _vm!.Canvas;

            var sb = new StringBuilder(90 * 40 * 13);

            for (int y = 0; y < 40; y++)
            {
                for (int x = 0; x < 90; x++)
                {
                    var cell = canvas[x, y];

                    char ch = cell.Char;

                    if (ch == '\0')
                        ch = ' ';

                    sb.Append(ch);

                    sb.Append(cell.Foreground.R.ToString("X2"));
                    sb.Append(cell.Foreground.G.ToString("X2"));
                    sb.Append(cell.Foreground.B.ToString("X2"));

                    sb.Append(cell.Background.R.ToString("X2"));
                    sb.Append(cell.Background.G.ToString("X2"));
                    sb.Append(cell.Background.B.ToString("X2"));
                }
            }

            return sb.ToString();
        }


        [JSInvokable]
        public void UpdateMouse(int x, int y)
        {
            BrowserMouse.X = x;
            BrowserMouse.Y = y;
        }

        [JSInvokable]
        public void MouseDown()
        {
            BrowserMouse.LeftButton = true;
        }

        [JSInvokable]
        public void MouseUp()
        {
            BrowserMouse.LeftButton = false;
        }

        public void Dispose()
        {
            _timer?.Dispose();
            _vm?.Stop();
        }
    }


    /// <summary>
    /// Implementazione dummy di IRenderer che non fa nulla, poiché la renderizzazione avviene direttamente in Blazor tramite l'HTML generato
    /// </summary>
    public class DummyRenderer : IRenderer
    {
        public void Render(
            CharCell[,] canvas,
            int width,
            int height,
            IReadOnlyList<DirtyRect> dirtyRects)
        {

        }

        public void ProcessEvents()
        {
        }
    }

    /// <summary>
    /// Classe statica per gestire lo stato del mouse nel browser, con proprietà per la posizione (X, Y) e lo stato del pulsante sinistro. Questi dati vengono aggiornati tramite metodi JSInvokable che vengono chiamati da JavaScript quando l'utente interagisce con il mouse sulla canvas di Blazor. La VM può accedere a queste proprietà per reagire agli input del mouse nei suoi script.
    /// </summary>
    public static class BrowserMouse
    {
        public static int X;

        public static int Y;

        public static bool LeftButton;
    }
}
