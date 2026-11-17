using InkFlow.Core;

namespace Input.Tests;

public class UndoStackTests
{
    private sealed class FakeCmd : IInkCommand
    {
        public int DoCount, UndoCount;
        public void Do() => DoCount++;
        public void Undo() => UndoCount++;
        public string Description => "fake";
    }

    [Fact]
    public void Push_executes_and_undo_reverts()
    {
        var stack = new UndoStack();
        var cmd = new FakeCmd();
        stack.Push(cmd);
        Assert.Equal(1, cmd.DoCount);
        Assert.True(stack.CanUndo);
        Assert.False(stack.CanRedo);

        stack.Undo();
        Assert.Equal(1, cmd.UndoCount);
        Assert.False(stack.CanUndo);
        Assert.True(stack.CanRedo);
    }

    [Fact]
    public void Redo_reexecutes()
    {
        var stack = new UndoStack();
        var cmd = new FakeCmd();
        stack.Push(cmd);
        stack.Undo();
        Assert.True(stack.Redo());
        Assert.Equal(2, cmd.DoCount);
    }

    [Fact]
    public void New_push_clears_redo_stack()
    {
        var stack = new UndoStack();
        stack.Push(new FakeCmd());
        stack.Undo();
        Assert.True(stack.CanRedo);
        stack.Push(new FakeCmd());
        Assert.False(stack.CanRedo);
    }

    [Fact]
    public void Undo_on_empty_returns_false()
    {
        var stack = new UndoStack();
        Assert.False(stack.Undo());
        Assert.False(stack.Redo());
    }
}
