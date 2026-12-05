namespace SEToolbox.Support
{
    using System;
    using System.Collections.Generic;

    public interface IUndoableAction
    {
        string Description { get; }
        void Execute();
        void Undo();
    }

    public sealed class DelegateUndoAction : IUndoableAction
    {
        private readonly Action _execute;
        private readonly Action _undo;

        public DelegateUndoAction(string description, Action execute, Action undo)
        {
            Description = description ?? "Action";
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _undo = undo ?? throw new ArgumentNullException(nameof(undo));
        }

        public string Description { get; }
        public void Execute() => _execute();
        public void Undo() => _undo();
    }

    public sealed class UndoManager
    {
        private readonly LinkedList<IUndoableAction> _undoStack = new LinkedList<IUndoableAction>();
        private readonly Stack<IUndoableAction> _redoStack = new Stack<IUndoableAction>();
        private readonly int _maxHistory;

        public UndoManager(int maxHistory = 100)
        {
            _maxHistory = Math.Max(1, maxHistory);
        }

        public bool CanUndo => _undoStack.Count > 0;
        public bool CanRedo => _redoStack.Count > 0;
        public int UndoCount => _undoStack.Count;
        public int RedoCount => _redoStack.Count;

        public void Execute(IUndoableAction action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            action.Execute();
            _undoStack.AddLast(action);
            while (_undoStack.Count > _maxHistory)
                _undoStack.RemoveFirst();
            _redoStack.Clear();
        }

        public bool Undo()
        {
            if (_undoStack.Count == 0)
                return false;

            var action = _undoStack.Last.Value;
            _undoStack.RemoveLast();
            action.Undo();
            _redoStack.Push(action);
            return true;
        }

        public bool Redo()
        {
            if (_redoStack.Count == 0)
                return false;

            var action = _redoStack.Pop();
            action.Execute();
            _undoStack.AddLast(action);
            return true;
        }

        public void Clear()
        {
            _undoStack.Clear();
            _redoStack.Clear();
        }
    }
}
