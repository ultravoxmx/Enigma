namespace Enigma.Compiler;

public enum TokenType
{
    Let, If, Else, While, Print, Sleep,
    Function, Return, // <--- NUOVI TOKEN
    Identifier, Number, String,
    Assign, Plus, Minus, Star, Slash, Percent,
    PlusPlus, MinusMinus,
    EqualEqual, Greater, Less,
    OpenBrace, CloseBrace, OpenParen, CloseParen, SemiColon, Comma, // <--- Aggiunto Comma (,)
    Screen, WriteScreen, FlushScreen, ColorScreen, TitleScreen,Service, Spawn, SysBroadcast, Global, ClearScreen, Button, EOF
}

// Nodi AST aggiuntivi
public record SleepNode(ASTNode DurationExpression) : ASTNode;
public record UpdateNode(string Name, TokenType Op) : ASTNode; // Gestisce x++ e x--


public record Token(TokenType Type, string Value, int Line);

public class Lexer
{
    private readonly string _source;
    private int _pos = 0;
    private int _line = 1;

    public Lexer(string source) => _source = source;

    public List<Token> Tokenize()
    {
        var tokens = new List<Token>();
        while (_pos < _source.Length)
        {
            char current = _source[_pos];

            if (current == '\n') { _line++; _pos++; continue; }
            if (char.IsWhiteSpace(current)) { _pos++; continue; }

            // Commenti a singola riga
            if (current == '/' && Peek() == '/')
            {
                while (_pos < _source.Length && _source[_pos] != '\n') _pos++;
                continue;
            }

            if (current == ';') { tokens.Add(new Token(TokenType.SemiColon, ";", _line)); _pos++; continue; }
            if (current == '{') { tokens.Add(new Token(TokenType.OpenBrace, "{", _line)); _pos++; continue; }
            if (current == '}') { tokens.Add(new Token(TokenType.CloseBrace, "}", _line)); _pos++; continue; }
            if (current == '(') { tokens.Add(new Token(TokenType.OpenParen, "(", _line)); _pos++; continue; }
            if (current == ')') { tokens.Add(new Token(TokenType.CloseParen, ")", _line)); _pos++; continue; }
            //if (current == '+') { tokens.Add(new Token(TokenType.Plus, "+", _line)); _pos++; continue; }
            //if (current == '-') { tokens.Add(new Token(TokenType.Minus, "-", _line)); _pos++; continue; }
            if (current == '*') { tokens.Add(new Token(TokenType.Star, "*", _line)); _pos++; continue; }
            if (current == '/') { tokens.Add(new Token(TokenType.Slash, "/", _line)); _pos++; continue; }
            if (current == '%') { tokens.Add(new Token(TokenType.Percent, "%", _line)); _pos++; continue; }

            if (current == '+')
            {
                if (Peek() == '+') { _pos += 2; tokens.Add(new Token(TokenType.PlusPlus, "++", _line)); continue; }
                _pos++; tokens.Add(new Token(TokenType.Plus, "+", _line)); continue;
            }
            if (current == '-')
            {
                if (Peek() == '-') { _pos += 2; tokens.Add(new Token(TokenType.MinusMinus, "--", _line)); continue; }
                _pos++; tokens.Add(new Token(TokenType.Minus, "-", _line)); continue;
            }
            if (current == '=')
            {
                if (Peek() == '=') { _pos += 2; tokens.Add(new Token(TokenType.EqualEqual, "==", _line)); continue; }
                _pos++; tokens.Add(new Token(TokenType.Assign, "=", _line)); continue;
            }
            if (current == '>') { tokens.Add(new Token(TokenType.Greater, ">", _line)); _pos++; continue; }
            if (current == '<') { tokens.Add(new Token(TokenType.Less, "<", _line)); _pos++; continue; }
            if (current == ',') { tokens.Add(new Token(TokenType.Comma, ",", _line)); _pos++; continue; }

            // Stringhe Literals
            if (current == '"')
            {
                _pos++; // Salta " di apertura
                string str = "";
                while (_pos < _source.Length && _source[_pos] != '"') str += _source[_pos++];
                _pos++; // Salta " di chiusura
                tokens.Add(new Token(TokenType.String, str, _line));
                continue;
            }

            // Numeri
            if (char.IsDigit(current))
            {
                string num = "";
                while (_pos < _source.Length && char.IsDigit(_source[_pos])) num += _source[_pos++];
                tokens.Add(new Token(TokenType.Number, num, _line));
                continue;
            }

            // Identificatori e Parole Chiave
            if (char.IsLetter(current) || current == '_')
            {
                string ident = "";
                while (_pos < _source.Length &&
                      (
                          char.IsLetterOrDigit(_source[_pos]) ||
                          _source[_pos] == '_' ||
                          _source[_pos] == '.'
                      ))
                {
                    ident += _source[_pos++];
                }

                // All'interno del Lexer, dove analizzi le lettere:
                TokenType type = ident switch
                {
                    "let" => TokenType.Let,
                    "if" => TokenType.If,
                    "else" => TokenType.Else,
                    "while" => TokenType.While,
                    "print" => TokenType.Print,
                    "sleep" => TokenType.Sleep, // <--- ASSICURATI CHE CI SIA QUESTA RIGA
                                                // Nello switch delle stringhe letterali:
                    "function" => TokenType.Function,
                    "return" => TokenType.Return,
                    "screen" => TokenType.Screen,
                    "writeScreen" => TokenType.WriteScreen,
                    "flushScreen" => TokenType.FlushScreen,
                    // AGGIUNGERE QUESTI DUE CASI:
                    "colorScreen" => TokenType.ColorScreen,
                    "titleScreen" => TokenType.TitleScreen,
                    "spawn" => TokenType.Spawn,
                    "service" => TokenType.Service,
                    "sysBroadcast" => TokenType.SysBroadcast, // <-- AGGIUNGI QUESTO
                    "global" => TokenType.Global, // <-- AGGIUNGI QUESTO
                    "clearScreen" => TokenType.ClearScreen, // <-- AGGIUNGI QUESTO
                    "button" => TokenType.Button, // <-- AGGIUNGI QUESTO
                    _ => TokenType.Identifier
                };
                tokens.Add(new Token(type, ident, _line));
                continue;
            }

            throw new Exception($"Errore Lessicale alla linea {_line}: Carattere imprevisto '{current}'");
        }
        tokens.Add(new Token(TokenType.EOF, "", _line));
        return tokens;
    }

    private char Peek() => _pos + 1 < _source.Length ? _source[_pos + 1] : '\0';
}
