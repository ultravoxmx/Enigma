namespace Enigma.Runtime;

using Enigma.Core;
using Enigma.Graphics;
// ==============================================
/// <summary>
/// Represents a single character cell with associated foreground and background color information. 
/// </summary>
/// <remarks>This structure is typically used to model a character and its display attributes in text-based user
/// interfaces or console applications. It supports both ANSI color codes and strongly typed color representations for
/// compatibility with different rendering systems.</remarks>
public struct CharCell
{
    public char Char;

    public string AnsiColor;

    public EnigmaColor Foreground;

    public EnigmaColor Background;
}
// ==============================================
/// <summary>
/// Rappresenta una finestra virtuale con coordinate, dimensioni, titolo e stato, gestita da un processo proprietario.
/// Fornisce metodi e proprietà per il rendering, la manipolazione e l'interazione con la finestra all'interno di un
/// ambiente desktop virtuale.      
/// </summary>
/// <remarks>La classe VMWindow consente di gestire finestre virtuali, inclusi il movimento, il ridimensionamento,
/// la massimizzazione e il rendering su una tela globale. Supporta l'interazione tramite coordinate di clic per
/// rilevare azioni dell'utente come la selezione della barra del titolo, la chiusura o la massimizzazione. Le
/// dimensioni massime della finestra sono limitate dalla dimensione del buffer interno (80x24). L'accesso concorrente
/// alle istanze non è thread-safe.</remarks>
public class VMWindow
{
    public int Id { get; }
    public int OwnerPid { get; }
    // Coordinate e dimensioni correnti (dinamiche)
    // In VMWindow.cs -> Modifica le proprietà X e Y per consentire il movimento
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int PreviousX { get; set; }
    public int PreviousY { get; set; }
    public int PreviousWidth { get; set; }
    public int PreviousHeight { get; set; }
    public bool IsExclusiveFullscreen { get; set; }

    public bool DrawBorder { get; set; } = true;

    public bool CanReceiveFocus { get; set; } = true;

    public bool CanMove { get; set; } = true;

    public bool CanResize { get; set; } = true;

    public bool CanClose { get; set; } = true;

    private CharCell _cachedBackgroundCell;

    public bool CanMaximize { get; set; } = true;
    // Backup per il ripristino dallo schermo intero
    private int _origX, _origY, _origWidth, _origHeight;
    public bool IsMaximized { get; private set; } = false;
    public VMProcess? OwnerProcess { get; set; }
    public string Title { get; set; }
    public string CurrentColor { get; set; } = "\x1b[0m";
    public EnigmaColor BackgroundColor { get; set; } = new EnigmaColor(0, 0, 128);

    private CharCell[,] _buffer;
    public List<VMButton> Buttons { get; } = new();

    private int _nextButtonId = 1;
    public WindowLayerType Layer { get; set; } = WindowLayerType.Normal;
    public VMWindow(int id, int ownerPid, int x, int y, int width, int height)
    {
        Id = id; OwnerPid = ownerPid;
        X = _origX = x; Y = _origY = y;
        Width = _origWidth = width; Height = _origHeight = height;
        Title = $"PID {OwnerPid} - Win {Id}";

        // Allochiamo il buffer interno alla dimensione massima del desktop (80x24) 
        // per evitare crash quando la finestra si espande
        _buffer = new CharCell[width, height];
        Clear();

        _cachedBackgroundCell = new CharCell
                                {
                                    Char = ' ',
                                    Foreground =
                                        new EnigmaColor(
                                            255,
                                            255,
                                            255),
                                    Background =
                                        BackgroundColor
                                };
    }

    public int ClientX => X + 1;

    public int ClientY => Y + 1;

    public int ClientWidth => Width - 2;

    public int ClientHeight => Height - 2;
    public void SavePreviousBounds()
    {
        PreviousX = X;
        PreviousY = Y;
        PreviousWidth = Width;
        PreviousHeight = Height;
    }

    // Aggiungi questo metodo per verificare se il clic è avvenuto sulla barra del titolo
    public bool IsTitleBarClick(int clickX, int clickY)
    {
        int totalW = Width + 2;
        int btnStartX = X + totalW - 7; // Dove iniziano i pulsanti [M][X]

        // Il clic deve essere sulla riga superiore (Y), a destra del bordo iniziale 
        // e a sinistra dei pulsanti di controllo [M][X]
        return clickY == Y && clickX > X && clickX < btnStartX;
    }

    public int AddButton(
        int x,
        int y,
        string text)
    {
        var button =
            new VMButton
            {
                Id = _nextButtonId++,
                X = x,
                Y = y,
                Text = text
            };

        Buttons.Add(button);

        return button.Id;
    }

    public void Clear()
    {
        for (int i = 0; i < _buffer.GetLength(0); i++)
        {
            for (int j = 0; j < _buffer.GetLength(1); j++)
            {
                _buffer[i, j] = new CharCell
                {
                    Char = ' ',
                    AnsiColor = "\x1b[0m",
                    Foreground = new EnigmaColor(255, 255, 255),
                    Background = BackgroundColor
                };
            }
        }
    }

    public void Write(int localX, int localY, string text)
    {
        if (localY < 0 ||
            localY >= _buffer.GetLength(1))
        {
            return;
        }

        for (int i = 0; i < text.Length; i++)
        {
            int currentX = localX + i;
            if (currentX >= 0 && currentX < _buffer.GetLength(0))
            {
                _buffer[currentX, localY] = new CharCell
                {
                    Char = text[i],
                    AnsiColor = CurrentColor,
                    Foreground = new EnigmaColor(255, 255, 255),
                    Background = BackgroundColor
                };
            }
        }
    }

    // Attiva/Disattiva lo schermo intero
    public void ToggleMaximize(int maxWidth, int maxHeight)
    {
        if (IsMaximized)
        {
            // Ripristina le dimensioni originali (Modalità Finestra)
            X = _origX; Y = _origY; Width = _origWidth; Height = _origHeight;
            IsMaximized = false;
        }
        else
        {
            // Salva lo stato attuale e si espande a tutto schermo (lasciando spazio ai bordi esterni dell'OS)
            _origX = X; _origY = Y; _origWidth = Width; _origHeight = Height;
            X = 0; Y = 0;
            Width = maxWidth - 2;
            Height = maxHeight - 2;
            ResizeBuffer(Width, Height);   // Ridimensiona il buffer
            IsMaximized = true;
        }
    }

    public void RenderToGlobalCanvas(CharCell[,] canvas, int canvasWidth, int canvasHeight)
    {
        int clientOffsetX = DrawBorder ? 1 : 0;
        int clientOffsetY = DrawBorder ? 1 : 0;

        // --- Sfondo dell'area client ---
        for (int bx = 0; bx < Width; bx++)
        {
            for (int by = 0; by < Height; by++)
            {
                int gx = X + clientOffsetX + bx;
                int gy = Y + clientOffsetY + by;
                if (gx < 0 || gy < 0 || gx >= canvasWidth || gy >= canvasHeight)
                    continue;


                canvas[gx, gy] = new CharCell
                {
                    Char = ' ',
                    Foreground = new EnigmaColor(255, 255, 255),
                    Background = BackgroundColor
                };
            }
        }

        // --- Copia del buffer (contenuto della finestra) ---
        for (int lx = 0; lx < Width; lx++)
        {
            for (int ly = 0; ly < Height; ly++)
            {
                int gx = X + clientOffsetX + lx;
                int gy = Y + clientOffsetY + ly;
                if (gx >= 0 && gx < canvasWidth && gy >= 0 && gy < canvasHeight)
                {
                    CharCell cell = _buffer[lx, ly];
                    if (cell.Char != ' ')
                        canvas[gx, gy] = cell;
                }
            }
        }

        #region BUTTON RENDERING
        foreach (var button in Buttons)
        {
            string text =
                "[ " +
                button.Text +
                " ]";

            for (int i = 0;
                 i < text.Length;
                 i++)
            {
                int gx =
                    X + clientOffsetX +
                    button.X +
                    i;

                int gy =
                    Y + clientOffsetY +
                    button.Y;

                if (gx < 0 ||
                    gy < 0 ||
                    gx >= canvasWidth ||
                    gy >= canvasHeight)
                    continue;
                canvas[gx, gy] =
    new CharCell
    {
        Char = text[i],


        Foreground =
                    new EnigmaColor(
                        255,
                        255,
                        255),

        Background =
            button.IsPressed
                ? button.PressedColor
                : button.BackgroundColor
    };
            }
        }
        #endregion

        // --- Bordi e titlebar sempre visibili ---
        if (DrawBorder)
            DrawBorders(canvas, canvasWidth, canvasHeight);
    }

    public void ResizeBuffer(
    int width,
    int height)
    {
        Width = width;
        Height = height;

        _buffer = new CharCell[width, height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                _buffer[x, y] = new CharCell
                {
                    Char = ' ',
                    AnsiColor = CurrentColor
                };
            }
        }
    }

    private void DrawBorders(CharCell[,] canvas, int cw, int ch)
    {
        int totalW = Width + 2;
        int totalH = Height + 2;

        // Cella base per i bordi (colore del testo bianco, sfondo della barra)
        var borderCell = new CharCell
        {
            Foreground = new EnigmaColor(255, 255, 255), // bianco
            Background = BackgroundColor,
            AnsiColor = CurrentColor
        };

        for (int bx = 0; bx < totalW; bx++)
        {
            for (int by = 0; by < totalH; by++)
            {
                int gx = X + bx;
                int gy = Y + by;
                if (gx < 0 || gx >= cw || gy < 0 || gy >= ch) continue;

                // Angolo di ridimensionamento (in basso a destra)
                if (bx == totalW - 1 && by == totalH - 1)
                {
                    canvas[gx, gy] = new CharCell
                    {
                        Char = '┘',
                        Foreground = new EnigmaColor(255, 255, 255),
                        Background = BackgroundColor,
                        AnsiColor = "\x1b[97m"
                    };
                    continue; // Salta il disegno normale del bordo per questa cella
                }

                // Determina il carattere del bordo in base alla posizione
                char borderChar;
                if (bx == 0 && by == 0) borderChar = '┌';
                else if (bx == totalW - 1 && by == 0) borderChar = '┐';
                else if (bx == 0 && by == totalH - 1) borderChar = '└';
                else if (by == 0 || by == totalH - 1) borderChar = '─';
                else if (bx == 0 || bx == totalW - 1) borderChar = '│';
                else continue; // area interna, nessun bordo

                borderCell.Char = borderChar;
                canvas[gx, gy] = borderCell;
            }
        }

        // ---------- TITOLO ----------
        string label = $"[{Title}]";
        for (int i = 0; i < label.Length && i < Width - 8; i++)
        {
            int gx = X + 2 + i;
            if (gx >= 0 && gx < cw && Y >= 0 && Y < ch)
            {
                canvas[gx, Y] = new CharCell
                {
                    Char = label[i],
                    Foreground = new EnigmaColor(255, 255, 255),
                    Background = BackgroundColor,
                    AnsiColor = CurrentColor
                };
            }
        }

        // ---------- PULSANTI [■] e [X] ----------
        int btnStartX = X + totalW - 7;
        if (btnStartX >= 0 && btnStartX + 6 < cw && Y >= 0 && Y < ch)
        {
            // Pulsante massimizza/ripristina
            string maxIcon = IsMaximized ? "-" : "+";
            string maxColor = IsMaximized ? "\x1b[33m" : "\x1b[97m";
            canvas[btnStartX, Y] = new CharCell { Char = '[', Foreground = new EnigmaColor(255, 255, 255), Background = BackgroundColor, AnsiColor = CurrentColor };
            canvas[btnStartX + 1, Y] = new CharCell { Char = maxIcon[0], Foreground = new EnigmaColor(255, 255, 0), Background = BackgroundColor, AnsiColor = maxColor };
            canvas[btnStartX + 2, Y] = new CharCell { Char = ']', Foreground = new EnigmaColor(255, 255, 255), Background = BackgroundColor, AnsiColor = CurrentColor };

            // Pulsante chiudi
            canvas[btnStartX + 3, Y] = new CharCell { Char = '[', Foreground = new EnigmaColor(255, 255, 255), Background = BackgroundColor, AnsiColor = CurrentColor };
            canvas[btnStartX + 4, Y] = new CharCell { Char = 'X', Foreground = new EnigmaColor(255, 0, 0), Background = BackgroundColor, AnsiColor = "\x1b[31m" };
            canvas[btnStartX + 5, Y] = new CharCell { Char = ']', Foreground = new EnigmaColor(255, 255, 255), Background = BackgroundColor, AnsiColor = CurrentColor };
        }
    }

    // Aggiungi questo metodo per verificare se il clic ha colpito l'angolo in basso a destra
    public bool IsResizeCornerClick(int clickX, int clickY)
    {
        int totalW = Width + 2;
        int totalH = Height + 2;

        // L'angolo esatto si trova alle coordinate massime della cornice della finestra
        return clickX == (X + totalW - 1) && clickY == (Y + totalH - 1);
    }
    public bool ContainsPoint(int clickX, int clickY)
    {
        int totalW = Width + 2;
        int totalH = Height + 2;

        // Controlla se le coordinate del clic rientrano nel rettangolo fisico della finestra
        return clickX >= X && clickX < (X + totalW) &&
               clickY >= Y && clickY < (Y + totalH);
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="clickX"></param>
    /// <param name="clickY"></param>
    /// <returns></returns>
    // Verifica se si è cliccato sulla [X]
    public bool IsCloseButtonClick(int clickX, int clickY)
    {
        int totalW = Width + 2;
        int btnStartX = X + totalW - 7;
        return clickY == Y && clickX >= btnStartX + 3 && clickX <= btnStartX + 5;
    }
    /// <summary>
    /// 
    /// </summary>
    /// <param name="clickX"></param>
    /// <param name="clickY"></param>
    /// <returns></returns>
    // NUOVO: Verifica se si è cliccato sul pulsante Schermo Intero [■]
    public bool IsMaximizeButtonClick(int clickX, int clickY)
    {
        int totalW = Width + 2;
        int btnStartX = X + totalW - 7;
        return clickY == Y && clickX >= btnStartX && clickX <= btnStartX + 2;
    }
}
