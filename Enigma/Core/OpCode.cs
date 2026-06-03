namespace Enigma.Core;

public enum OpCode : byte
{
    Halt = 0x00,
    LoadConst = 0x01,
    StoreLocal = 0x02,
    LoadLocal = 0x03,
    Pop = 0x04,        // <--- AGGIUNGI QUESTO OPCODE

    // Matematica Estesa
    Add = 0x10,
    Sub = 0x11,
    Mul = 0x12,
    Div = 0x13,
    Mod = 0x14, // NUOVO: Resto della divisione (%)

    CompareEq = 0x20,
    CompareGt = 0x21,
    CompareLt = 0x22,

    Jump = 0x30,
    JumpIfFalse = 0x31,

    // NUOVI OPCODE PER LE FUNZIONI
    Call = 0x40,   // Salta all'indirizzo della funzione (4 byte indirizzo, 1 byte numero argomenti)
    Return = 0x41, // Ritorna al chiamante ripristinando il frame precedente

    // Controllo Concorrenza Esteso
    Sleep = 0xE0, // NUOVO: Sospende il processo corrente
    Print = 0xF0,

    // NUOVI OPCODE GRAFICI
    ScreenCreate    = 0xA0,     // Crea uno schermo virtuale (X, Y, Larghezza, Altezza) -> ritorna Handle
    ScreenWrite     = 0xA1,     // Scrive in uno schermo (Handle, X, Y, Testo)
    ScreenFlush     = 0xA2,     // Renderizza lo stato attuale sul desktop globale
                                // NUOVI OPCODE
    ScreenColor     = 0xA3,     // Imposta il colore corrente (Handle, CodiceColore)
    ScreenSetTitle  = 0xA4,     // Cambia il titolo della finestra (Handle, NuovoTitolo)
    SysBroadcast    = 0x50,
    LoadGlobal      = 0x05,
    StoreGlobal     = 0x06,
    ClearScreen     = 0x051,
    SysCall         = 0x052,
    ButtonCreate    = 0x053,
    // NUOVO OPCODE DEL KERNEL
    Spawn           = 0xB0  // Carica ed esegue un nuovo file binario al volo (1 parametro: percorso file)


}

public enum ConstantType : byte
{
    Integer = 0x01,
    String = 0x02
}
