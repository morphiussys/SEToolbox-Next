using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SEToolbox.Studio
{
    public sealed class StudioPaletteCommand
    {
        public string Category { get; set; }
        public string Name { get; set; }
        public string Shortcut { get; set; }
        public ICommand Command { get; set; }
        public object Parameter { get; set; }
        public Action DirectAction { get; set; }

        public bool IsAvailable => DirectAction != null || (Command != null && Command.CanExecute(Parameter));

        public Visibility HasShortcutVisibility =>
            string.IsNullOrWhiteSpace(Shortcut) ? Visibility.Collapsed : Visibility.Visible;
    }

    public partial class CommandPaletteWindow
    {
        private readonly List<StudioPaletteCommand> _allCommands;

        public CommandPaletteWindow(IEnumerable<StudioPaletteCommand> commands)
        {
            InitializeComponent();
            _allCommands = (commands ?? Enumerable.Empty<StudioPaletteCommand>()).ToList();
            ApplyFilter(string.Empty);
            Loaded += (_, __) => SearchBox.Focus();
        }

        private void ApplyFilter(string query)
        {
            var q = (query ?? string.Empty).Trim();
            var filtered = string.IsNullOrEmpty(q)
                ? _allCommands
                : _allCommands.Where(c =>
                    (c.Name != null && c.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (c.Category != null && c.Category.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (c.Shortcut != null && c.Shortcut.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();

            var ordered = filtered
                .OrderByDescending(c => c.IsAvailable)
                .ThenBy(c => c.Category)
                .ThenBy(c => c.Name)
                .ToList();

            CommandList.ItemsSource = ordered;
            var first = ordered.FirstOrDefault(c => c.IsAvailable);
            if (first != null)
                CommandList.SelectedItem = first;
        }

        private void ExecuteSelected()
        {
            var entry = CommandList.SelectedItem as StudioPaletteCommand;
            if (entry == null || !entry.IsAvailable)
                return;

            Close();
            if (entry.DirectAction != null)
                entry.DirectAction();
            else if (entry.Command != null && entry.Command.CanExecute(entry.Parameter))
                entry.Command.Execute(entry.Parameter);
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter(SearchBox.Text);

        private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                ExecuteSelected();
                e.Handled = true;
            }
            else if (e.Key == Key.Down && CommandList.Items.Count > 0)
            {
                var next = Math.Min(CommandList.SelectedIndex + 1, CommandList.Items.Count - 1);
                CommandList.SelectedIndex = next < 0 ? 0 : next;
                CommandList.ScrollIntoView(CommandList.SelectedItem);
                e.Handled = true;
            }
            else if (e.Key == Key.Up && CommandList.Items.Count > 0)
            {
                CommandList.SelectedIndex = Math.Max(CommandList.SelectedIndex - 1, 0);
                CommandList.ScrollIntoView(CommandList.SelectedItem);
                e.Handled = true;
            }
        }

        private void CommandList_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ExecuteSelected();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        }

        private void CommandList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => ExecuteSelected();
    }
}
