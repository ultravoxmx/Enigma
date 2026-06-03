namespace Enigma.Compiler;

public abstract record ASTNode;
public record ProgramNode(List<ASTNode> Statements) : ASTNode;
public record VarDeclNode(string Name, ASTNode Expression) : ASTNode;
public record AssignNode(string Name, ASTNode Expression) : ASTNode;
public record PrintNode(ASTNode Expression) : ASTNode;
public record IfNode(ASTNode Condition, List<ASTNode> ThenBranch, List<ASTNode> ElseBranch) : ASTNode;
public record WhileNode(ASTNode Condition, List<ASTNode> Body) : ASTNode;
public record NumberNode(int Value) : ASTNode;
public record StringNode(string Value) : ASTNode;
public record VariableNode(string Name) : ASTNode;
public record BinaryOpNode(ASTNode Left, TokenType Op, ASTNode Right) : ASTNode;
public record FunctionDeclNode(string Name, List<string> Parameters, List<ASTNode> Body) : ASTNode;
public record ReturnNode(ASTNode Expression) : ASTNode;
public record CallNode(string Name, List<ASTNode> Arguments) : ASTNode;
public record ScreenCreateNode(ASTNode X, ASTNode Y, ASTNode Width, ASTNode Height) : ASTNode;
public record ScreenWriteNode(ASTNode Handle, ASTNode X, ASTNode Y, ASTNode Text) : ASTNode;
public record ScreenFlushNode : ASTNode;
public record ScreenColorNode(ASTNode Handle, ASTNode ColorCode) : ASTNode;
public record ScreenSetTitleNode(ASTNode Handle, ASTNode TitleText) : ASTNode;
public record SpawnNode(ASTNode PathExpression) : ASTNode;
public record ServiceDeclNode : ASTNode;
public record SysMessage(int SenderPid, int MsgType, object Payload);
public record SysBroadcastNode(ASTNode MsgTypeExpr, ASTNode PayloadExpr) : ASTNode;
public record GlobalVarDeclNode(string Name, ASTNode Expression) : ASTNode;
public record ClearScreenNode(ASTNode? FillChar) : ASTNode;
public record ButtonCreateNode(
    ASTNode WindowHandle,
    ASTNode X,
    ASTNode Y,
    ASTNode Text) : ASTNode;