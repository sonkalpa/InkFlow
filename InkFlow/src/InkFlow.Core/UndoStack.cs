namespace InkFlow.Core;

/// <summary>A reversible edit. Do() applies forward, Undo() reverts. Commands must be small objects.</summary>
public interface IInkCommand
{
    void Do();
    void Undo();
    string Description { get; }
}

/// <summary>Classic two-stack undo/redo.</summary>
public sealed class UndoStack
{
    private readonly Stack<IInkCommand> _undo = new();
    private readonly Stack<IInkCommand> _redo = new();

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public int Count => _undo.Count;

    public event Action? Changed;

    public void Push(IInkCommand cmd)
    {
        cmd.Do();
        _undo.Push(cmd);
        _redo.Clear();
        Changed?.Invoke();
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        var cmd = _undo.Pop();
        cmd.Undo();
        _redo.Push(cmd);
        Changed?.Invoke();
        return true;
    }

    public bool Redo()
    {
        if (_redo.Count == 0) return false;
        var cmd = _redo.Pop();
        cmd.Do();
        _undo.Push(cmd);
        Changed?.Invoke();
        return true;
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        Changed?.Invoke();
    }
}
