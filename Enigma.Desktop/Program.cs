using Enigma.Compiler;
using Enigma.Runtime;

namespace Enigma;

class Program
{
    static void Main(string[] args)
    {
        // FORZA LA CONSOLE AD USARE L'OUTPUT UNICODE UTF-8
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.InputEncoding = System.Text.Encoding.UTF8;

        var vm = new SchedulerVM();

        // SCRIP 1: Finestra Timer (Ciano)
        string scriptTimer = "let win = screen(2, 2, 20, 4); colorScreen(win, 6); titleScreen(win, \"Timer\"); let s = 1; while(1) { writeScreen(win, 1, 1, \"CONTO\"); writeScreen(win, 1, 2, \"Sec:\"); writeScreen(win, 6, 2, s); flushScreen(); sleep 100; s++; }";

        // SCRIPT 2: Finestra Notifiche (Verde)
        string scriptLog = "let display = screen(26, 2, 25, 4); colorScreen(display, 2); titleScreen(display, \"Log\"); let l = 1; while(1) { writeScreen(display, 1, 1, \"NOTIFICHE\"); writeScreen(display, 1, 2, \"Loop:\"); writeScreen(display, 7, 2, l); titleScreen(display, \"TEST \"+ l); flushScreen(); sleep 300; l++; }";

        // SCRIPT 3: Nuova Finestra di Controllo aggiuntiva (Gialla)
        string scriptControl = "let ctrl = screen(15, 10, 30, 4); colorScreen(ctrl, 3); titleScreen(ctrl, \"Kernel Control\"); while(1) { writeScreen(ctrl, 1, 1, \"EnigmaOS Kernel v1.0\"); writeScreen(ctrl, 1, 2, \"Stato: IN ESECUZIONE\"); flushScreen(); sleep 1000; }";

        // Compilazione indipendente delle N istanze
        byte[] bin1 = new BytecodeCompiler().CompileProject(new Parser(new Lexer(scriptTimer).Tokenize()).Parse());
        byte[] bin2 = new BytecodeCompiler().CompileProject(new Parser(new Lexer(scriptLog).Tokenize()).Parse());
        byte[] bin3 = new BytecodeCompiler().CompileProject(new Parser(new Lexer(scriptControl).Tokenize()).Parse());

        // Registrazione dinamica nella VM
        vm.LoadScript("Timer_Worker", bin1);
        vm.LoadScript("Log_Worker", bin2);
        vm.LoadScript("Kernel_Worker", bin3);

        // Avvio dello scheduler concorrente
        vm.RunAll(instructionsPerSlice: 10);
        Console.ReadLine();
    }
}
