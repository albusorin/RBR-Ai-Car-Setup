using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;

namespace RbrSetup.Core.Editing
{
    /// <summary>
    /// Undo and redo for one CarSetup. It listens to CarSetup.ValueChanged, so every change is
    /// recorded however it was made.
    ///
    /// Grouping: changes made inside a BeginEdit scope become one step (a linked left/right edit,
    /// a brake bias change that moves two pressures). Merging: a step that changes the same
    /// parameters as the previous step, within MergeWindow seconds, is folded into it, so dragging
    /// a slider is one step rather than hundreds. A step whose changes cancel out is dropped.
    /// </summary>
    public sealed class UndoHistory : IDisposable
    {
        private readonly CarSetup _setup;
        private readonly Func<double> _clock;
        private readonly List<Step> _undo = new List<Step>();
        private readonly List<Step> _redo = new List<Step>();
        private Step _open;
        private int _depth;
        private bool _applying;
        private bool _mergeBlocked;

        /// <param name="setup">The setup to track.</param>
        /// <param name="clock">Seconds, for merging; defaults to a monotonic clock. Tests pass a fake one.</param>
        /// <param name="mergeWindowSeconds">Same-parameter steps closer together than this are merged.</param>
        /// <param name="capacity">Oldest steps are dropped beyond this many.</param>
        public UndoHistory(CarSetup setup, Func<double> clock = null, double mergeWindowSeconds = 1.0, int capacity = 500)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _clock = clock ?? (() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
            MergeWindow = mergeWindowSeconds;
            Capacity = Math.Max(1, capacity);
            _setup.ValueChanged += OnValueChanged;
        }

        /// <summary>Undo or redo availability, or the descriptions, may have changed.</summary>
        public event Action Changed;

        public double MergeWindow { get; }
        public int Capacity { get; }
        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;
        public int UndoCount => _undo.Count;
        public int RedoCount => _redo.Count;

        /// <summary>What Undo would revert, e.g. "Spring rate (FL, FR)"; null if nothing.</summary>
        public string UndoDescription => CanUndo ? _undo[_undo.Count - 1].Describe() : null;

        public string RedoDescription => CanRedo ? _redo[_redo.Count - 1].Describe() : null;

        /// <summary>
        /// Groups every change until the returned object is disposed into one undo step.
        /// Scopes can nest; only the outermost one commits.
        /// </summary>
        public IDisposable BeginEdit(string label = null)
        {
            if (_depth++ == 0) _open = new Step(label);
            return new Scope(this);
        }

        public bool Undo()
        {
            if (!CanUndo || _depth > 0) return false;

            var step = Pop(_undo);
            Apply(step, undo: true);
            _redo.Add(step);
            _mergeBlocked = true; // the next edit must not fold into an older step
            Changed?.Invoke();
            return true;
        }

        public bool Redo()
        {
            if (!CanRedo || _depth > 0) return false;

            var step = Pop(_redo);
            Apply(step, undo: false);
            _undo.Add(step);
            _mergeBlocked = true;
            Changed?.Invoke();
            return true;
        }

        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
            Changed?.Invoke();
        }

        public void Dispose() => _setup.ValueChanged -= OnValueChanged;

        // ------------------------------------------------------------------ recording

        private void OnValueChanged(ParameterDefinition definition, double oldValue, double newValue)
        {
            if (_applying) return;

            if (_depth > 0)
            {
                _open.Record(definition, oldValue, newValue);
                return;
            }

            var step = new Step(null);
            step.Record(definition, oldValue, newValue);
            Commit(step);
        }

        private void EndEdit()
        {
            if (_depth == 0 || --_depth > 0) return;
            var step = _open;
            _open = null;
            Commit(step);
        }

        private void Commit(Step step)
        {
            if (step == null || step.IsNoOp) return;

            step.Time = _clock();
            var top = _undo.Count > 0 ? _undo[_undo.Count - 1] : null;

            if (!_mergeBlocked && top != null && top.HasSameParameters(step) && step.Time - top.Time <= MergeWindow)
            {
                top.MergeFrom(step);
                if (top.IsNoOp) _undo.RemoveAt(_undo.Count - 1);
            }
            else
            {
                _undo.Add(step);
                if (_undo.Count > Capacity) _undo.RemoveAt(0);
            }

            _redo.Clear();
            _mergeBlocked = false;
            Changed?.Invoke();
        }

        private void Apply(Step step, bool undo)
        {
            _applying = true;
            try
            {
                // Undo in reverse order, so a parameter touched twice ends on its earliest value.
                var changes = undo ? step.Changes.AsEnumerable().Reverse() : step.Changes;
                foreach (var change in changes)
                {
                    if (_setup.IsPresent(change.Definition))
                        _setup.SetExact(change.Definition, undo ? change.Old : change.New);
                }
            }
            finally
            {
                _applying = false;
            }
        }

        private static Step Pop(List<Step> stack)
        {
            var step = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            return step;
        }

        // ------------------------------------------------------------------ types

        private sealed class Scope : IDisposable
        {
            private UndoHistory _history;

            public Scope(UndoHistory history) => _history = history;

            public void Dispose()
            {
                _history?.EndEdit();
                _history = null; // disposing twice must not end an outer scope
            }
        }

        private sealed class Change
        {
            public ParameterDefinition Definition;
            public double Old;
            public double New;
        }

        /// <summary>One undoable step: the first old and last new value of each parameter it touched.</summary>
        private sealed class Step
        {
            private readonly Dictionary<string, Change> _byId = new Dictionary<string, Change>(StringComparer.Ordinal);

            public Step(string label) => Label = label;

            public string Label { get; }
            public double Time { get; set; }
            public List<Change> Changes { get; } = new List<Change>();

            public bool IsNoOp => Changes.All(c => c.Old.Equals(c.New));

            public void Record(ParameterDefinition definition, double oldValue, double newValue)
            {
                if (_byId.TryGetValue(definition.Id, out var existing))
                {
                    existing.New = newValue;
                    return;
                }

                var change = new Change { Definition = definition, Old = oldValue, New = newValue };
                _byId.Add(definition.Id, change);
                Changes.Add(change);
            }

            public bool HasSameParameters(Step other) =>
                _byId.Count == other._byId.Count && other._byId.Keys.All(_byId.ContainsKey);

            public void MergeFrom(Step later)
            {
                foreach (var change in later.Changes) Record(change.Definition, change.Old, change.New);
                Time = later.Time;
            }

            public string Describe()
            {
                if (Label != null) return Label;
                if (Changes.Count == 1) return Changes[0].Definition.FullName;

                // Linked edits: "Spring rate (FL, FR)".
                string name = Changes[0].Definition.DisplayName;
                if (Changes.All(c => c.Definition.DisplayName == name && c.Definition.Corner.HasValue))
                    return $"{name} ({string.Join(", ", Changes.Select(c => c.Definition.Corner.Value.ShortName()))})";

                return $"{Changes.Count} changes";
            }
        }
    }
}
