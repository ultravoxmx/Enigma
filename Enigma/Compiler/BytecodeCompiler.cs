using System;
using System.Collections.Generic;
using System.IO;
using Enigma.Core;

namespace Enigma.Compiler;

public class BytecodeCompiler
{
    private readonly MemoryStream _codeStream = new();
    private readonly BinaryWriter _codeWriter;
    private readonly List<(ConstantType Type, object Value)> _constantPool = new();
    private Dictionary<string, ushort> _localVariables = new();
    private Dictionary<string, ushort> _globalVariables = new();
    private bool _insideFunction = false;
    private ushort _nextLocalId = 0;
    private readonly Dictionary<string, (int Address, byte ParamCount)> _methodTable = new();
    private bool _isBackgroundService = false;
    // Aggiungi questi due campi alla classe
    private ushort _nextGlobalId = 0;
    public BytecodeCompiler() => _codeWriter = new BinaryWriter(_codeStream);

    private ushort RegisterConstant(ConstantType type, object value)
    {
        for (ushort i = 0; i < _constantPool.Count; i++)
        {
            if (_constantPool[i].Type == type && _constantPool[i].Value.Equals(value)) return i;
        }
        _constantPool.Add((type, value));
        return (ushort)(_constantPool.Count - 1);
    }

    public byte[] CompileProject(ProgramNode program)
    {
        // 1. Pre-registrazione delle funzioni nella Method Table (calcolo lunghezze preliminari fisso)
        // Per semplicità e stabilità in linea, separiamo le funzioni dal codice globale tramite jump fisici deterministici.
        // Resettiamo il flag per questa compilazione
        _isBackgroundService = program.Statements.Any(s => s is ServiceDeclNode);

        // Scriviamo un salto iniziale
        _codeWriter.Write((byte)OpCode.Jump);

        long mainJumpAddressPlaceholder = _codeStream.Position;

        _codeWriter.Write(0);

        // ========================================
        // PRE-REGISTRAZIONE GLOBALI
        // ========================================

        foreach (var stmt in program.Statements)
        {
            if (stmt is GlobalVarDeclNode g)
            {
                if (!_globalVariables.ContainsKey(g.Name))
                    _globalVariables[g.Name] = _nextGlobalId++;
            }
        }

        // ========================================
        // COMPILAZIONE FUNZIONI
        // ========================================

        foreach (var stmt in program.Statements.Where(s => s is FunctionDeclNode))
        {
            CompileStatement(stmt);
        }

        // 3. Il codice principale inizia ESATTAMENTE qui
        int mainEntryPointAddress = (int)_codeStream.Position;

        // 4. Compila lo script globale
        foreach (var stmt in program.Statements.Where(s => s is not FunctionDeclNode))
        {
            CompileStatement(stmt);
        }

        // Fine del programma globale
        _codeWriter.Write((byte)OpCode.Halt);
        _codeWriter.Flush();

        // Risoluzione dell'unico salto iniziale protetto
        long currentPos = _codeStream.Position;
        _codeStream.Position = mainJumpAddressPlaceholder;
        _codeWriter.Write(mainEntryPointAddress);
        _codeStream.Position = currentPos;

        // 5. Impacchettamento del file binario strutturato (.enigma)
        using var finalStream = new MemoryStream();
        using var finalWriter = new BinaryWriter(finalStream);

        finalWriter.Write(new byte[] { 0x45, 0x4E, 0x49, 0x47 }); // 1. "ENIG" (4 byte)
        finalWriter.Write((ushort)1);                             // 2. Versione (2 byte)
        finalWriter.Write((byte)(_isBackgroundService ? 1 : 0)); // 3. Flag Servizio (1 byte)
        finalWriter.Write(0);

        // Scrittura Method Table
        finalWriter.Write((ushort)_methodTable.Count);
        foreach (var method in _methodTable)
        {
            finalWriter.Write(method.Key);
            finalWriter.Write(method.Value.Address);
            finalWriter.Write(method.Value.ParamCount);
        }

        // Scrittura Constant Pool
        finalWriter.Write((ushort)_constantPool.Count);
        foreach (var constant in _constantPool)
        {
            finalWriter.Write((byte)constant.Type);
            if (constant.Type == ConstantType.Integer) finalWriter.Write((int)constant.Value);
            else if (constant.Type == ConstantType.String) finalWriter.Write((string)constant.Value);
        }

        // Scrittura flusso istruzioni completo
        byte[] bytecodeInstructions = _codeStream.ToArray();
        finalWriter.Write(bytecodeInstructions.Length);
        finalWriter.Write(bytecodeInstructions);

        finalWriter.Flush();
        return finalStream.ToArray();
    }

    private void CompileStatement(ASTNode node)
    {
        //if (node is FunctionDeclNode funcDecl)
        //{
        //    _methodTable[funcDecl.Name] = ((int)_codeStream.Position, (byte)funcDecl.Parameters.Count);

        //    var oldLocals = _localVariables;
        //    var oldId = _nextLocalId;
        //    _localVariables = new Dictionary<string, ushort>();
        //    _nextLocalId = 0;

        //    foreach (var paramName in funcDecl.Parameters) _localVariables[paramName] = _nextLocalId++;
        //    foreach (var stmt in funcDecl.Body) CompileStatement(stmt);

        //    _codeWriter.Write((byte)OpCode.Return);

        //    _localVariables = oldLocals;
        //    _nextLocalId = oldId;
        //}
        // In CompileStatement → FunctionDeclNode, imposta il flag
        if (node is FunctionDeclNode funcDecl)
        {
            _methodTable[funcDecl.Name] =
                ((int)_codeStream.Position,
                (byte)funcDecl.Parameters.Count);

            var oldLocals = _localVariables;
            var oldId = _nextLocalId;

            _insideFunction = true;

            _localVariables = new Dictionary<string, ushort>();
            _nextLocalId = 0;

            foreach (var paramName in funcDecl.Parameters)
                _localVariables[paramName] = _nextLocalId++;

            foreach (var stmt in funcDecl.Body)
                CompileStatement(stmt);

            _codeWriter.Write((byte)OpCode.Return);

            _localVariables = oldLocals;
            _nextLocalId = oldId;

            _insideFunction = false;
        }
        else if (node is SysBroadcastNode broadcastNode)
        {
            CompileExpression(broadcastNode.PayloadExpr);  // Spinge il payload sullo stack
            CompileExpression(broadcastNode.MsgTypeExpr);  // Spinge il tipo sullo stack
            _codeWriter.Write((byte)OpCode.SysBroadcast);
        }
        else if (node is SpawnNode sn)
        {
            CompileExpression(sn.PathExpression); // Carica la stringa del percorso sullo stack
            _codeWriter.Write((byte)OpCode.Spawn);
        }
        else if (node is ClearScreenNode cs)
        {
            if (cs.FillChar != null)
            {
                CompileExpression(cs.FillChar);
            }
            else
            {
                ushort idx =
                    RegisterConstant(
                        ConstantType.String,
                        " "
                    );

                _codeWriter.Write((byte)OpCode.LoadConst);
                _codeWriter.Write(idx);
            }

            _codeWriter.Write((byte)OpCode.ClearScreen);
        }
        else if (node is GlobalVarDeclNode g)
        {
            CompileExpression(g.Expression);

            if (!_globalVariables.ContainsKey(g.Name))
                _globalVariables[g.Name] = _nextGlobalId++;

            _codeWriter.Write((byte)OpCode.StoreGlobal);
            _codeWriter.Write(_globalVariables[g.Name]);
        }
        else if (node is ScreenColorNode sc)
        {
            CompileExpression(sc.Handle);
            CompileExpression(sc.ColorCode);
            _codeWriter.Write((byte)OpCode.ScreenColor);
        }
        else if (node is ScreenSetTitleNode st)
        {
            CompileExpression(st.Handle);
            CompileExpression(st.TitleText);
            _codeWriter.Write((byte)OpCode.ScreenSetTitle);
        }

        else if (node is ReturnNode returnNode)
        {
            CompileExpression(returnNode.Expression);
            _codeWriter.Write((byte)OpCode.Return);
        }
        else if (node is ButtonCreateNode bc)
        {
            CompileExpression(
                bc.WindowHandle);

            CompileExpression(
                bc.X);

            CompileExpression(
                bc.Y);

            CompileExpression(
                bc.Text);

            _codeWriter.Write(
                (byte)OpCode.ButtonCreate);
        }
        else if (node is VarDeclNode varDecl)
        {
            CompileExpression(varDecl.Expression);
            if (_insideFunction)
            {
                if (!_localVariables.ContainsKey(varDecl.Name))
                    _localVariables[varDecl.Name] = _nextLocalId++;

                _codeWriter.Write((byte)OpCode.StoreLocal);
                _codeWriter.Write(_localVariables[varDecl.Name]);
            }
            else
            {
                if (!_globalVariables.ContainsKey(varDecl.Name))
                    _globalVariables[varDecl.Name] = _nextGlobalId++;

                _codeWriter.Write((byte)OpCode.StoreGlobal);
                _codeWriter.Write(_globalVariables[varDecl.Name]);
            }
        }
        // CompileStatement → AssignNode
        else if (node is AssignNode assign)
        {
            CompileExpression(assign.Expression);
            if (_insideFunction && _localVariables.TryGetValue(assign.Name, out ushort localId))
            {
                _codeWriter.Write((byte)OpCode.StoreLocal);
                _codeWriter.Write(localId);
            }
            else if (_globalVariables.TryGetValue(assign.Name, out ushort globalId))
            {
                _codeWriter.Write((byte)OpCode.StoreGlobal);
                _codeWriter.Write(globalId);
            }
            else throw new Exception($"Variabile non definita: {assign.Name}");
        }
        else if (node is PrintNode printNode)
        {
            CompileExpression(printNode.Expression);
            _codeWriter.Write((byte)OpCode.Print);
        }
        else if (node is ScreenWriteNode sw)
        {
            CompileExpression(sw.Handle);
            CompileExpression(sw.X);
            CompileExpression(sw.Y);
            CompileExpression(sw.Text);
            _codeWriter.Write((byte)OpCode.ScreenWrite);
        }
        else if (node is ScreenFlushNode)
        {
            _codeWriter.Write((byte)OpCode.ScreenFlush);
        }
        else if (node is IfNode ifNode)
        {
            CompileExpression(ifNode.Condition);
            _codeWriter.Write((byte)OpCode.JumpIfFalse);
            long jumpIfFalseAddressPlaceholder = _codeStream.Position;
            _codeWriter.Write(0);

            foreach (var stmt in ifNode.ThenBranch) CompileStatement(stmt);

            if (ifNode.ElseBranch.Count > 0)
            {
                _codeWriter.Write((byte)OpCode.Jump);
                long jumpOutAddressPlaceholder = _codeStream.Position;
                _codeWriter.Write(0);

                int elseStart = (int)_codeStream.Position;
                foreach (var stmt in ifNode.ElseBranch) CompileStatement(stmt);
                int postElsePos = (int)_codeStream.Position;

                long save = _codeStream.Position;
                _codeStream.Position = jumpIfFalseAddressPlaceholder; _codeWriter.Write(elseStart);
                _codeStream.Position = jumpOutAddressPlaceholder; _codeWriter.Write(postElsePos);
                _codeStream.Position = save;
            }
            else
            {
                int postThenPos = (int)_codeStream.Position;
                long save = _codeStream.Position;
                _codeStream.Position = jumpIfFalseAddressPlaceholder; _codeWriter.Write(postThenPos);
                _codeStream.Position = save;
            }
        }
        else if (node is WhileNode whileNode)
        {
            int loopStartPos = (int)_codeStream.Position;
            CompileExpression(whileNode.Condition);

            _codeWriter.Write((byte)OpCode.JumpIfFalse);
            long jumpIfFalseAddressPlaceholder = _codeStream.Position;
            _codeWriter.Write(0); // Spazio per l'indirizzo di uscita

            foreach (var stmt in whileNode.Body) CompileStatement(stmt);

            _codeWriter.Write((byte)OpCode.Jump);
            _codeWriter.Write(loopStartPos); // Salto per ricontrollare la condizione
            _codeWriter.Flush();

            int loopEndPos = (int)_codeStream.Position;

            // Fixup sicuro e circoscritto della fine del ciclo
            long savePos = _codeStream.Position;
            _codeStream.Position = jumpIfFalseAddressPlaceholder;
            _codeWriter.Write(loopEndPos);
            _codeStream.Position = savePos;
        }
        else if (node is SleepNode sleepNode)
        {
            CompileExpression(sleepNode.DurationExpression);
            _codeWriter.Write((byte)OpCode.Sleep);
        }
        else
        {
            CompileExpression(node);
            _codeWriter.Write((byte)OpCode.Pop);
        }
    }

    private void CompileExpression(ASTNode node)
    {
        if (node is NumberNode num)
        {
            ushort idx = RegisterConstant(ConstantType.Integer, num.Value);
            _codeWriter.Write((byte)OpCode.LoadConst); _codeWriter.Write(idx);
        }

        else if (node is StringNode str)
        {
            ushort idx = RegisterConstant(ConstantType.String, str.Value);
            _codeWriter.Write((byte)OpCode.LoadConst); _codeWriter.Write(idx);
        }
        else if (node is VariableNode varNode)
        {
            if (_insideFunction &&
                _localVariables.TryGetValue(varNode.Name, out ushort localId))
            {
                _codeWriter.Write((byte)OpCode.LoadLocal);
                _codeWriter.Write(localId);
            }
            else if (_globalVariables.TryGetValue(varNode.Name, out ushort globalId))
            {
                _codeWriter.Write((byte)OpCode.LoadGlobal);
                _codeWriter.Write(globalId);
            }
            else
            {
                throw new Exception($"Variabile non definita: {varNode.Name}");
            }
        }
        else if (node is ScreenCreateNode sc)
        {
            CompileExpression(sc.X);
            CompileExpression(sc.Y);
            CompileExpression(sc.Width);
            CompileExpression(sc.Height);
            _codeWriter.Write((byte)OpCode.ScreenCreate);
        }
        else if (node is ButtonCreateNode bc)
        {
            Console.WriteLine(
                "COMPILING BUTTON");

            CompileExpression(
                bc.WindowHandle);

            CompileExpression(
                bc.X);

            CompileExpression(
                bc.Y);

            CompileExpression(
                bc.Text);

            _codeWriter.Write(
                (byte)OpCode.ButtonCreate);
        }
        else if (node is CallNode call)
        {
            //
            // SYSCALL
            //
            if (call.Name.StartsWith("SysCall."))
            {
                foreach (var arg in call.Arguments)
                    CompileExpression(arg);

                string sysName =
                    call.Name.Substring("SysCall.".Length);

                SysCall sysCall = sysName switch
                {
                    "GetProcessCount" => SysCall.GetProcessCount,
                    "GetProcessPID" => SysCall.GetProcessPID,
                    "GetProcessName" => SysCall.GetProcessName,
                    "GetProcessState" => SysCall.GetProcessState,
                    "KillProcess" => SysCall.KillProcess,
                    "SetDesktop" => SysCall.SetDesktop,

                    _ => throw new Exception(
                        $"SysCall sconosciuta: {sysName}")
                };

                _codeWriter.Write((byte)OpCode.SysCall);
                _codeWriter.Write((byte)sysCall);
            }
            else
            {
                foreach (var arg in call.Arguments)
                    CompileExpression(arg);

                ushort funcNameConstIdx =
                    RegisterConstant(
                        ConstantType.String,
                        call.Name
                    );

                _codeWriter.Write((byte)OpCode.Call);
                _codeWriter.Write(funcNameConstIdx);
            }
        }
        else if (node is UpdateNode updateNode)
        {
            ushort localId = 0; ushort globalId = 0;
            bool isLocal = _insideFunction && _localVariables.TryGetValue(updateNode.Name, out localId);
            bool isGlobal = !isLocal && _globalVariables.TryGetValue(updateNode.Name, out globalId);

            if (!isLocal && !isGlobal)
                throw new Exception($"Variabile non definita: {updateNode.Name}");

            // Load
            if (isLocal) { _codeWriter.Write((byte)OpCode.LoadLocal); _codeWriter.Write(localId); }
            else { _codeWriter.Write((byte)OpCode.LoadGlobal); _codeWriter.Write(globalId); }

            // +1 o -1
            ushort oneIdx = RegisterConstant(ConstantType.Integer, 1);
            _codeWriter.Write((byte)OpCode.LoadConst);
            _codeWriter.Write(oneIdx);
            _codeWriter.Write((byte)(updateNode.Op == TokenType.PlusPlus ? OpCode.Add : OpCode.Sub));

            // Store
            if (isLocal) { _codeWriter.Write((byte)OpCode.StoreLocal); _codeWriter.Write(localId); }
            else { _codeWriter.Write((byte)OpCode.StoreGlobal); _codeWriter.Write(globalId); }
        }

        else if (node is BinaryOpNode bin)
        {
            CompileExpression(bin.Left); CompileExpression(bin.Right);
            OpCode op = bin.Op switch
            {
                TokenType.Plus => OpCode.Add,
                TokenType.Minus => OpCode.Sub,
                TokenType.Star => OpCode.Mul,
                TokenType.Slash => OpCode.Div,
                TokenType.Percent => OpCode.Mod,
                TokenType.EqualEqual => OpCode.CompareEq,
                TokenType.Greater => OpCode.CompareGt,
                TokenType.Less => OpCode.CompareLt,
                _ => throw new NotImplementedException()
            };
            _codeWriter.Write((byte)op);
        }
    }
}