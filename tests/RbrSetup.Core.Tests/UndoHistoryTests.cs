using System.Collections.Generic;
using RbrSetup.Core.Editing;
using RbrSetup.Core.Lsp;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class UndoHistoryTests
    {
        private static readonly ParameterDefinition SpringLF = ParameterCatalog.Get("SpringDamperLF.SpringStiffness");
        private static readonly ParameterDefinition SpringRF = ParameterCatalog.Get("SpringDamperRF.SpringStiffness");
        private static readonly ParameterDefinition TyreRB = ParameterCatalog.Get("TyreRB.Pressure");

        private double _now;
        private readonly CarSetup _setup;
        private readonly UndoHistory _history;

        public UndoHistoryTests()
        {
            _setup = SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;
            _history = new UndoHistory(_setup, () => _now, mergeWindowSeconds: 1.0);
        }

        [Fact]
        public void Undo_and_redo_a_single_change()
        {
            _setup.Set(SpringLF, 60000);

            Assert.True(_history.Undo());
            Assert.Equal(50000, _setup.Get(SpringLF));
            Assert.True(_history.CanRedo);

            Assert.True(_history.Redo());
            Assert.Equal(60000, _setup.Get(SpringLF));
        }

        [Fact]
        public void Grouped_changes_undo_in_one_step()
        {
            using (_history.BeginEdit())
                _setup.SetDisplayLinked(SpringLF, 60, linkSides: true);

            Assert.Equal(1, _history.UndoCount);
            Assert.Equal("Spring rate (FL, FR)", _history.UndoDescription);

            _history.Undo();
            Assert.Equal(50000, _setup.Get(SpringLF));
            Assert.Equal(50000, _setup.Get(SpringRF));
        }

        [Fact]
        public void Slider_drag_within_the_window_is_one_step_keeping_the_first_old_value()
        {
            foreach (double value in new[] { 51000.0, 52000, 53000, 54000 })
            {
                _setup.Set(SpringLF, value);
                _now += 0.1;
            }

            Assert.Equal(1, _history.UndoCount);
            _history.Undo();
            Assert.Equal(50000, _setup.Get(SpringLF));
        }

        [Fact]
        public void Changes_further_apart_than_the_window_are_separate_steps()
        {
            _setup.Set(SpringLF, 51000);
            _now += 5;
            _setup.Set(SpringLF, 52000);

            Assert.Equal(2, _history.UndoCount);
        }

        [Fact]
        public void Different_parameters_are_separate_steps()
        {
            _setup.Set(SpringLF, 51000);
            _setup.Set(TyreRB, 200000);

            Assert.Equal(2, _history.UndoCount);
        }

        [Fact]
        public void A_new_edit_after_undo_clears_redo_and_does_not_merge_into_older_steps()
        {
            _setup.Set(SpringLF, 51000); // step 1
            _setup.Set(TyreRB, 200000);  // step 2 (different parameter)
            _history.Undo();             // step 1 is now on top, still inside the merge window

            _now += 0.1;
            _setup.Set(SpringLF, 53000); // would merge into step 1 if merging were not blocked after undo

            Assert.False(_history.CanRedo);
            Assert.Equal(2, _history.UndoCount);
            _history.Undo();
            Assert.Equal(51000, _setup.Get(SpringLF));
        }

        [Fact]
        public void A_change_dragged_back_to_where_it_started_leaves_no_step()
        {
            _setup.Set(SpringLF, 55000);
            _setup.Set(SpringLF, 50000);

            Assert.False(_history.CanUndo);
        }

        [Fact]
        public void Undo_restores_out_of_range_file_values_exactly()
        {
            var setup = CarSetupMapper.Read(LspParser.Parse("((\"CarSetup\" TyreLF (\":-D\" Pressure 900000)))"));
            var history = new UndoHistory(setup, () => 0);
            var tyre = ParameterCatalog.Get("TyreLF.Pressure");

            setup.Set(tyre, 200000);
            history.Undo();

            Assert.Equal(900000, setup.Get(tyre)); // Set would have clamped this to 3.5 bar
        }

        [Fact]
        public void Undo_raises_value_changed_but_is_not_recorded_again()
        {
            var events = new List<string>();
            _setup.ValueChanged += (d, o, n) => events.Add(d.Id);
            _setup.Set(SpringLF, 60000);

            _history.Undo();

            Assert.Equal(2, events.Count);
            Assert.Equal(0, _history.UndoCount);
            Assert.Equal(1, _history.RedoCount);
        }

        [Fact]
        public void Oldest_steps_are_dropped_beyond_capacity()
        {
            var history = new UndoHistory(_setup, () => _now, capacity: 3);
            for (int i = 1; i <= 5; i++)
            {
                _setup.Set(SpringLF, 50000 + i * 1000);
                _now += 5;
            }

            Assert.Equal(3, history.UndoCount);
        }

        [Fact]
        public void Labels_describe_the_step()
        {
            using (_history.BeginEdit("Front brake bias"))
                _setup.Brakes.FrontBias = 0.6;

            Assert.Equal("Front brake bias", _history.UndoDescription);

            _now += 5;
            _setup.Set(TyreRB, 200000);
            Assert.Equal("Pressure (RR)", _history.UndoDescription);
        }

        [Fact]
        public void Changed_fires_for_record_undo_and_redo()
        {
            int count = 0;
            _history.Changed += () => count++;

            _setup.Set(SpringLF, 60000);
            _history.Undo();
            _history.Redo();

            Assert.Equal(3, count);
        }
    }

    public class RecentFilesTests
    {
        private static readonly string Root = System.IO.Path.GetTempPath();
        private static string P(string name) => System.IO.Path.Combine(Root, name);

        [Fact]
        public void Newest_first_without_duplicates()
        {
            var recent = new RecentFiles();
            recent.Add(P("a.lsp"));
            recent.Add(P("b.lsp"));
            recent.Add(P("a.lsp"));

            Assert.Equal(new[] { P("a.lsp"), P("b.lsp") }, recent.Items);
        }

        [Fact]
        public void Duplicates_are_detected_case_insensitively()
        {
            var recent = new RecentFiles();
            recent.Add(P("Gravel.lsp"));
            recent.Add(P("GRAVEL.LSP"));

            Assert.Single(recent.Items);
            Assert.Equal(P("GRAVEL.LSP"), recent.Items[0]);
        }

        [Fact]
        public void Capacity_is_respected()
        {
            var recent = new RecentFiles(capacity: 2);
            recent.Add(P("a.lsp"));
            recent.Add(P("b.lsp"));
            recent.Add(P("c.lsp"));

            Assert.Equal(new[] { P("c.lsp"), P("b.lsp") }, recent.Items);
        }

        [Fact]
        public void Initial_list_keeps_its_order()
        {
            var recent = new RecentFiles(initial: new[] { P("new.lsp"), P("old.lsp") });

            Assert.Equal(new[] { P("new.lsp"), P("old.lsp") }, recent.Items);
        }

        [Fact]
        public void Missing_files_can_be_pruned()
        {
            var recent = new RecentFiles(initial: new[] { P("keep.lsp"), P("gone.lsp") });

            int removed = recent.RemoveMissing(path => path.EndsWith("keep.lsp"));

            Assert.Equal(1, removed);
            Assert.Equal(new[] { P("keep.lsp") }, recent.Items);
        }
    }
}
