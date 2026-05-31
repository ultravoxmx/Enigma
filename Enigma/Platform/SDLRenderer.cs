using SDL2;
using Enigma.Runtime;
using Enigma.Graphics;
using System;
using System.Collections.Generic;
using System.IO;

namespace Enigma.Platform;

public class SDLRenderer : IRenderer, IInput
{
    private IntPtr _window;
    private IntPtr _renderer;

    private const int CellWidth = 16;
    private const int CellHeight = 20;

    private IntPtr _font;

    public int MouseX { get; private set; }
    public int MouseY { get; private set; }
    public bool LeftButton { get; private set; }

    private readonly Queue<ConsoleKeyInfo> _keyQueue = new();

    public SDLRenderer(int canvasWidth, int canvasHeight)
    {
        SDL.SDL_Init(SDL.SDL_INIT_VIDEO);
        SDL_ttf.TTF_Init();

        SDL.SDL_SetHint(SDL.SDL_HINT_RENDER_SCALE_QUALITY, "0");

        SDL.SDL_ShowCursor(SDL.SDL_ENABLE);
        SDL.SDL_SetCursor(SDL.SDL_CreateSystemCursor(SDL.SDL_SystemCursor.SDL_SYSTEM_CURSOR_ARROW));

        string fontPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "Assets",
            "8514SYS.FON");

        _font = SDL_ttf.TTF_OpenFont(fontPath, 16);

        if (_font == IntPtr.Zero)
        {
            throw new Exception($"Unable to load font: {fontPath}");
        }

        _window = SDL.SDL_CreateWindow(
            "ENIGMA SDL",
            SDL.SDL_WINDOWPOS_CENTERED,
            SDL.SDL_WINDOWPOS_CENTERED,
            canvasWidth * CellWidth,
            canvasHeight * CellHeight,
            SDL.SDL_WindowFlags.SDL_WINDOW_SHOWN);

        _renderer = SDL.SDL_CreateRenderer(
            _window,
            -1,
            SDL.SDL_RendererFlags.SDL_RENDERER_ACCELERATED |
            SDL.SDL_RendererFlags.SDL_RENDERER_PRESENTVSYNC);
    }

    public void ProcessEvents()
    {
        while (SDL.SDL_PollEvent(out SDL.SDL_Event e) == 1)
        {
            switch (e.type)
            {
                case SDL.SDL_EventType.SDL_QUIT:
                    Environment.Exit(0);
                    break;

                case SDL.SDL_EventType.SDL_MOUSEMOTION:
                    MouseX = e.motion.x / CellWidth;
                    MouseY = e.motion.y / CellHeight;
                    break;

                case SDL.SDL_EventType.SDL_MOUSEBUTTONDOWN:
                    if (e.button.button == SDL.SDL_BUTTON_LEFT) LeftButton = true;
                    break;

                case SDL.SDL_EventType.SDL_MOUSEBUTTONUP:
                    if (e.button.button == SDL.SDL_BUTTON_LEFT) LeftButton = false;
                    break;

                case SDL.SDL_EventType.SDL_KEYDOWN:
                    ConsoleKey key = ConvertKey(e.key.keysym.sym);
                    char ch = (char)e.key.keysym.sym;
                    _keyQueue.Enqueue(
                        new ConsoleKeyInfo(
                            ch,
                            ConvertKey(e.key.keysym.sym),
                            false,
                            false,
                            false));
                    break;
            }
        }
    }

    private ConsoleKey ConvertKey(SDL.SDL_Keycode key)
    {
        return key switch
        {
            SDL.SDL_Keycode.SDLK_ESCAPE => ConsoleKey.Escape,
            SDL.SDL_Keycode.SDLK_F1 => ConsoleKey.F1,
            SDL.SDL_Keycode.SDLK_F2 => ConsoleKey.F2,
            SDL.SDL_Keycode.SDLK_F3 => ConsoleKey.F3,
            _ => ConsoleKey.NoName
        };
    }

    public void Render(CharCell[,] canvas, int width, int height, IReadOnlyList<DirtyRect> dirtyRects)
    {
        SDL.SDL_SetRenderDrawColor(_renderer, 0, 0, 0, 255);
        //SDL.SDL_RenderClear(_renderer);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                CharCell cell = canvas[x, y];

                int screenX = x * CellWidth;
                int screenY = y * CellHeight;

                SDL.SDL_Rect rect = new SDL.SDL_Rect
                {
                    x = screenX,
                    y = screenY,
                    w = CellWidth,
                    h = CellHeight
                };

                // 1. Sfondo della cella
                SDL.SDL_SetRenderDrawColor(_renderer, cell.Background.R, cell.Background.G, cell.Background.B, 255);
                SDL.SDL_RenderFillRect(_renderer, ref rect);

                if (cell.Char == ' ' || cell.Char == '\0')
                    continue;

                // 2. Disegno geometrico hardware di sicurezza per i bordi (Usa EnigmaColor)
                bool isBorder = DisegnaBordoPrimitivo(cell.Char, screenX, screenY, cell.Foreground);
                if (isBorder)
                    continue;

                // 3. Rendering standard del testo via TTF
                SDL.SDL_Color fg = new SDL.SDL_Color { r = cell.Foreground.R, g = cell.Foreground.G, b = cell.Foreground.B, a = 255 };
                string text = cell.Char.ToString();

                IntPtr surface = SDL_ttf.TTF_RenderUTF8_Blended(_font, text, fg);
                if (surface == IntPtr.Zero)
                {
                    surface = SDL_ttf.TTF_RenderUTF8_Blended(_font, "?", fg);
                    if (surface == IntPtr.Zero) continue;
                }

                IntPtr texture = SDL.SDL_CreateTextureFromSurface(_renderer, surface);
                if (texture == IntPtr.Zero)
                {
                    SDL.SDL_FreeSurface(surface);
                    continue;
                }

                SDL.SDL_QueryTexture(texture, out _, out _, out int textW, out int textH);

                SDL.SDL_Rect dst = new SDL.SDL_Rect
                {
                    x = screenX + (CellWidth - textW) / 2,
                    y = screenY + (CellHeight - textH) / 2,
                    w = textW,
                    h = textH
                };

                SDL.SDL_RenderCopy(_renderer, texture, IntPtr.Zero, ref dst);

                SDL.SDL_DestroyTexture(texture);
                SDL.SDL_FreeSurface(surface);
            }
        }

        SDL.SDL_RenderPresent(_renderer);
    }

    // Cambiato l'argomento finale in EnigmaColor per allinearsi al progetto
    private bool DisegnaBordoPrimitivo(char c, int x, int y, EnigmaColor color)
    {
        SDL.SDL_SetRenderDrawColor(_renderer, color.R, color.G, color.B, 255);
        int midX = x + (CellWidth / 2);
        int midY = y + (CellHeight / 2);

        switch (c)
        {
            case '─':
            case '═':
                SDL.SDL_RenderDrawLine(_renderer, x, midY, x + CellWidth, midY);
                return true;

            case '│':
            case '║':
                SDL.SDL_RenderDrawLine(_renderer, midX, y, midX, y + CellHeight);
                return true;

            case '┌':
            case '╔':
                SDL.SDL_RenderDrawLine(_renderer, midX, midY, x + CellWidth, midY);
                SDL.SDL_RenderDrawLine(_renderer, midX, midY, midX, y + CellHeight);
                return true;

            case '┐':
            case '╗':
                SDL.SDL_RenderDrawLine(_renderer, x, midY, midX, midY);
                SDL.SDL_RenderDrawLine(_renderer, midX, midY, midX, y + CellHeight);
                return true;

            case '└':
            case '╚':
                SDL.SDL_RenderDrawLine(_renderer, midX, y, midX, midY);
                SDL.SDL_RenderDrawLine(_renderer, midX, midY, x + CellWidth, midY);
                return true;

            case '┘':
            case '╝':
                SDL.SDL_RenderDrawLine(_renderer, midX, y, midX, midY);
                SDL.SDL_RenderDrawLine(_renderer, x, midY, midX, midY);
                return true;

            case '├':
                SDL.SDL_RenderDrawLine(_renderer, midX, y, midX, y + CellHeight);
                SDL.SDL_RenderDrawLine(_renderer, midX, midY, x + CellWidth, midY);
                return true;

            case '┤':
                SDL.SDL_RenderDrawLine(_renderer, midX, y, midX, y + CellHeight);
                SDL.SDL_RenderDrawLine(_renderer, x, midY, midX, midY);
                return true;
        }

        return false;
    }

    public void UpdateMouse() { }
    public bool KeyAvailable() => _keyQueue.Count > 0;
    public ConsoleKeyInfo ReadKey(bool intercept) => _keyQueue.Dequeue();
}