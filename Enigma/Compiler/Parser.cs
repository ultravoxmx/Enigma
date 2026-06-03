namespace Enigma.Compiler;

public class Parser
{
    private readonly List<Token> _tokens;
    private int _current = 0;

    public Parser(List<Token> tokens) => _tokens = tokens;

    private Token Peek() => _tokens[_current];
    private Token Advance() => _tokens[_current++];
    private bool Check(TokenType type) => Peek().Type == type;
    private bool Match(TokenType type) { if (Check(type)) { Advance(); return true; } return false; }
    private void Consume(TokenType type, string message) { if (!Match(type)) throw new Exception($"Errore Sintattico (Linea {Peek().Line}): {message}"); }

    public ProgramNode Parse()
    {
        var statements = new List<ASTNode>();
        while (!Check(TokenType.EOF)) statements.Add(ParseStatement());
        return new ProgramNode(statements);
    }
    /// <summary>
    /// 
    /// </summary>
    /// <returns></returns>
    /// <exception cref="Exception"></exception>
    private ASTNode ParseStatement()
    {
        if (Match(TokenType.WriteScreen))
        {
            Consume(TokenType.OpenParen, "Attesa '(' dopo writeScreen.");
            var handle = ParseExpression(); Consume(TokenType.Comma, "Attesa ','.");
            var x = ParseExpression(); Consume(TokenType.Comma, "Attesa ','.");
            var y = ParseExpression(); Consume(TokenType.Comma, "Attesa ','.");
            var text = ParseExpression();
            Consume(TokenType.CloseParen, "Attesa ')' di chiusura.");
            Consume(TokenType.SemiColon, "Atteso ';'.");
            return new ScreenWriteNode(handle, x, y, text);
        }
        if (Match(TokenType.SysBroadcast))
        {
            Consume(TokenType.OpenParen, "Attesa '(' dopo sysBroadcast.");
            var typeExpr = ParseExpression();
            Consume(TokenType.Comma, "Attesa ','.");
            var payloadExpr = ParseExpression();
            Consume(TokenType.CloseParen, "Attesa ')'.");
            Consume(TokenType.SemiColon, "Atteso ';'.");
            return new SysBroadcastNode(typeExpr, payloadExpr);
        }
        if (Match(TokenType.FlushScreen))
        {
            Consume(TokenType.OpenParen, "Attesa '('.");
            Consume(TokenType.CloseParen, "Attesa ')'.");
            Consume(TokenType.SemiColon, "Atteso ';'.");
            return new ScreenFlushNode();
        }
        if (Match(TokenType.Service))
        {
            Consume(TokenType.SemiColon, "Atteso ';' dopo service.");
            return new ServiceDeclNode();
        }
        // INSERIRE QUI PRIMA DEGLI IDENTIFICATORI:
        if (Match(TokenType.ColorScreen))
        {
            Consume(TokenType.OpenParen, "Attesa '(' dopo colorScreen.");
            var handle = ParseExpression(); Consume(TokenType.Comma, "Attesa ','.");
            var color = ParseExpression();
            Consume(TokenType.CloseParen, "Attesa ')'."); Consume(TokenType.SemiColon, "Atteso ';'.");
            return new ScreenColorNode(handle, color);
        }

        if (Match(TokenType.TitleScreen))
        {
            Consume(TokenType.OpenParen, "Attesa '(' dopo titleScreen.");
            var handle = ParseExpression(); Consume(TokenType.Comma, "Attesa ','.");
            var title = ParseExpression();
            Consume(TokenType.CloseParen, "Attesa ')'."); Consume(TokenType.SemiColon, "Atteso ';'.");
            return new ScreenSetTitleNode(handle, title);
        }
        if (Match(TokenType.ClearScreen))
        {
            Consume(TokenType.OpenParen,
                "Attesa '(' dopo clearScreen.");

            ASTNode? fill = null;

            if (!Check(TokenType.CloseParen))
            {
                fill = ParseExpression();
            }

            Consume(TokenType.CloseParen,
                "Attesa ')'.");

            Consume(TokenType.SemiColon,
                "Atteso ';'.");

            return new ClearScreenNode(fill);
        }
        if (Match(TokenType.Function))
        {
            string name = Advance().Value;
            Consume(TokenType.OpenParen, "Attesa '(' dopo il nome della funzione.");
            var parameters = new List<string>();
            if (!Check(TokenType.CloseParen))
            {
                do
                {
                    parameters.Add(Advance().Value);
                } while (Match(TokenType.Comma));
            }
            Consume(TokenType.CloseParen, "Attesa ')' dopo i parametri.");

            Consume(TokenType.OpenBrace, "Attesa '{' per il corpo della funzione.");
            var body = new List<ASTNode>();
            while (!Check(TokenType.CloseBrace) && !Check(TokenType.EOF)) body.Add(ParseStatement());
            Consume(TokenType.CloseBrace, "Attesa '}' di chiusura funzione.");

            return new FunctionDeclNode(name, parameters, body);
        }

        if (Match(TokenType.Global))
        {
            string name = Advance().Value;

            Consume(TokenType.Assign,
                "Atteso '='.");

            var expr = ParseExpression();

            Consume(TokenType.SemiColon,
                "Atteso ';'.");

            return new GlobalVarDeclNode(name, expr);
        }

        if (Match(TokenType.Return))
        {
            var expr = ParseExpression();
            Consume(TokenType.SemiColon, "Atteso ';' dopo return.");
            return new ReturnNode(expr);
        }

        if (Match(TokenType.Sleep))
        {
            var durationExpr = ParseExpression();
            Consume(TokenType.SemiColon, "Atteso ';' dopo l'istruzione sleep.");
            return new SleepNode(durationExpr);
        }

        if (Check(TokenType.Identifier))
        {
            string name = Advance().Value;
            if (Peek().Type == TokenType.OpenParen)
            {
                Consume(TokenType.OpenParen, "");
                var args = new List<ASTNode>();
                if (!Check(TokenType.CloseParen))
                {
                    do { args.Add(ParseExpression()); } while (Match(TokenType.Comma));
                }
                Consume(TokenType.CloseParen, "Attesa ')' chiusura parametri.");
                Consume(TokenType.SemiColon, "Atteso ';' dopo la chiamata di funzione.");
                return new CallNode(name, args);
            }
            if (Match(TokenType.Assign))
            {
                var expr = ParseExpression();
                Consume(TokenType.SemiColon, "Atteso ';'.");
                return new AssignNode(name, expr);
            }
            // NUOVO: Gestione x++ e x-- come statement autonomo
            if (Match(TokenType.PlusPlus) || Match(TokenType.MinusMinus))
            {
                TokenType op = _tokens[_current - 1].Type;
                Consume(TokenType.SemiColon, "Atteso ';' dopo l'operatore di incremento/decremento.");
                return new UpdateNode(name, op);
            }
            throw new Exception($"Operazione non valida sull'identificatore: {name}");
        }

        if (Match(TokenType.Let))
        {
            string name = Advance().Value;
            Consume(TokenType.Assign, "Atteso '=' dopo il nome della variabile.");
            var expr = ParseExpression();
            Consume(TokenType.SemiColon, "Atteso ';' a fine istruzione.");
            return new VarDeclNode(name, expr);
        }
        if (Match(TokenType.Print))
        {
            var expr = ParseExpression();
            Consume(TokenType.SemiColon, "Atteso ';' a fine istruzione.");
            return new PrintNode(expr);
        }
        if (Match(TokenType.If))
        {
            Consume(TokenType.OpenParen, "Attesa '(' dopo 'if'.");
            var condition = ParseExpression();
            Consume(TokenType.CloseParen, "Attesa ')' dopo la condizione dell'if.");

            Consume(TokenType.OpenBrace, "Attesa '{' per iniziare il blocco Then.");
            var thenBranch = new List<ASTNode>();
            while (!Check(TokenType.CloseBrace) && !Check(TokenType.EOF)) thenBranch.Add(ParseStatement());
            Consume(TokenType.CloseBrace, "Attesa '}' di chiusura blocco Then.");

            var elseBranch = new List<ASTNode>();
            if (Match(TokenType.Else))
            {
                Consume(TokenType.OpenBrace, "Attesa '{' per iniziare il blocco Else.");
                while (!Check(TokenType.CloseBrace) && !Check(TokenType.EOF)) elseBranch.Add(ParseStatement());
                Consume(TokenType.CloseBrace, "Attesa '}' di chiusura blocco Else.");
            }
            return new IfNode(condition, thenBranch, elseBranch);
        }
        if (Match(TokenType.While))
        {
            Consume(TokenType.OpenParen, "Attesa '(' dopo 'while'.");
            var condition = ParseExpression();
            Consume(TokenType.CloseParen, "Attesa ')' dopo la condizione del while.");

            Consume(TokenType.OpenBrace, "Attesa '{' per il corpo del while.");
            var body = new List<ASTNode>();
            while (!Check(TokenType.CloseBrace) && !Check(TokenType.EOF)) body.Add(ParseStatement());
            Consume(TokenType.CloseBrace, "Attesa '}' di chiusura corpo while.");

            return new WhileNode(condition, body);
        }
        if (Match(TokenType.Spawn))
        {
            Consume(TokenType.OpenParen, "Attesa '(' dopo spawn.");
            var path = ParseExpression();
            Consume(TokenType.CloseParen, "Attesa ')'."); Consume(TokenType.SemiColon, "Atteso ';'.");
            return new SpawnNode(path);
        }
        // Se inizia con identificatore può essere una riassegnazione (es: x = 10;)
        if (Check(TokenType.Identifier))
        {
            string name = Advance().Value;
            Consume(TokenType.Assign, "Atteso '=' per riassegnazione.");
            var expr = ParseExpression();
            Consume(TokenType.SemiColon, "Atteso ';'.");
            return new AssignNode(name, expr);
        }

        throw new Exception($"Istruzione non riconosciuta: '{Peek().Value}'");
    }

    private ASTNode ParseExpression() => ParseEquality();

    private ASTNode ParseEquality()
    {
        var left = ParseComparison();
        while (Match(TokenType.EqualEqual))
        {
            var op = _tokens[_current - 1].Type;
            var right = ParseComparison();
            left = new BinaryOpNode(left, op, right);
        }
        return left;
    }

    private ASTNode ParseComparison()
    {
        var left = ParseTerm();
        while (Match(TokenType.Greater) || Match(TokenType.Less))
        {
            var op = _tokens[_current - 1].Type;
            var right = ParseTerm();
            left = new BinaryOpNode(left, op, right);
        }
        return left;
    }

    private ASTNode ParseTerm()
    {
        var left = ParseFactor();
        while (Match(TokenType.Plus) || Match(TokenType.Minus))
        {
            var op = _tokens[_current - 1].Type;
            var right = ParseFactor();
            left = new BinaryOpNode(left, op, right);
        }
        return left;
    }

    private ASTNode ParseFactor()
    {
        var left = ParsePrimary();
        while (Match(TokenType.Star) || Match(TokenType.Slash) || Match(TokenType.Percent))
        {
            var op = _tokens[_current - 1].Type;
            var right = ParsePrimary();
            left = new BinaryOpNode(left, op, right);
        }
        return left;
    }

    private ASTNode ParsePrimary()
    {
        if (Match(TokenType.Screen))
        {
            Consume(TokenType.OpenParen, "Attesa '(' dopo screen.");
            var x = ParseExpression(); Consume(TokenType.Comma, "Attesa ','.");
            var y = ParseExpression(); Consume(TokenType.Comma, "Attesa ','.");
            var w = ParseExpression(); Consume(TokenType.Comma, "Attesa ','.");
            var h = ParseExpression();
            Consume(TokenType.CloseParen, "Attesa ')' di chiusura.");
            return new ScreenCreateNode(x, y, w, h);
        }
        if (Match(TokenType.Button))
        {
            Consume(
                TokenType.OpenParen,
                "Attesa '(' dopo button.");

            var handle =
                ParseExpression();

            Consume(
                TokenType.Comma,
                "Attesa ','.");

            var x =
                ParseExpression();

            Consume(
                TokenType.Comma,
                "Attesa ','.");

            var y =
                ParseExpression();

            Consume(
                TokenType.Comma,
                "Attesa ','.");

            var text =
                ParseExpression();

            Consume(
                TokenType.CloseParen,
                "Attesa ')'.");

            return new ButtonCreateNode(
                handle,
                x,
                y,
                text);
        }
        if (Match(TokenType.ColorScreen))
        {
            Consume(TokenType.OpenParen, "Attesa '(' dopo colorScreen.");
            var handle = ParseExpression(); Consume(TokenType.Comma, "Attesa ','.");
            var color = ParseExpression();
            Consume(TokenType.CloseParen, "Attesa ')'."); Consume(TokenType.SemiColon, "Atteso ';'.");
            return new ScreenColorNode(handle, color);
        }
        if (Match(TokenType.TitleScreen))
        {
            Consume(TokenType.OpenParen, "Attesa '(' dopo titleScreen.");
            var handle = ParseExpression(); Consume(TokenType.Comma, "Attesa ','.");
            var title = ParseExpression();
            Consume(TokenType.CloseParen, "Attesa ')'."); Consume(TokenType.SemiColon, "Atteso ';'.");
            return new ScreenSetTitleNode(handle, title);
        }

        //
        // SUPPORTO PARENTESI
        //
        if (Match(TokenType.OpenParen))
        {
            var expr =
                ParseExpression();

            Consume(
                TokenType.CloseParen,
                "Attesa ')'.");

            return expr;
        }

        if (Match(TokenType.Number)) return new NumberNode(int.Parse(_tokens[_current - 1].Value));
        if (Match(TokenType.String)) return new StringNode(_tokens[_current - 1].Value);
        if (Check(TokenType.Identifier))
        {
            string name = Advance().Value;
            if (Match(TokenType.OpenParen)) // È una chiamata a funzione!
            {
                var args = new List<ASTNode>();
                if (!Check(TokenType.CloseParen))
                {
                    do { args.Add(ParseExpression()); } while (Match(TokenType.Comma));
                }
                Consume(TokenType.CloseParen, "Attesa ')' chiusura parametri.");
                return new CallNode(name, args);
            }
            return new VariableNode(name);
        }
        throw new Exception($"Espressione primaria mancante o invalida: {Peek().Value}");
    }

}
