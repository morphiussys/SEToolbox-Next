using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SEToolbox.Views
{
    public class PaletteCommandEntry
    {
        public string Category { get; set; }
        public string Name { get; set; }
        public string Shortcut { get; set; }
        public ICommand Command { get; set; }
        public object Parameter { get; set; }
        public Action DirectAction { get; set; }

        public bool IsAvailable
        {
            get
            {
                if (DirectAction != null)
                    return true;
                return Command != null && Command.CanExecute(Parameter);
            }
        }

        public Visibility HasShortcutVisibility =>
            string.IsNullOrWhiteSpace(Shortcut) ? Visibility.Collapsed : Visibility.Visible;
    }

    public partial class WindowCommandPalette
    {
        private readonly List<PaletteCommandEntry> _allCommands;

        public WindowCommandPalette(IEnumerable<PaletteCommandEntry> commands)
        {
            InitializeComponent();
            _allCommands = (commands ?? Enumerable.Empty<PaletteCommandEntry>()).ToList();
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

            // Prefer available commands first when filtering or browsing
            var ordered = filtered
                .OrderByDescending(c => c.IsAvailable)
                .ThenBy(c => c.Category)
                .ThenBy(c => c.Name)
                .ToList();

            CommandList.ItemsSource = ordered;
            var firstAvailable = ordered.FirstOrDefault(c => c.IsAvailable);
            if (firstAvailable != null)
            {
                CommandList.SelectedItem = firstAvailable;
            }
        }

        private void ExecuteSelected()
        {
            var entry = CommandList.SelectedItem as PaletteCommandEntry;
            if (entry == null || !entry.IsAvailable)
                return;

            Close();
            if (entry.DirectAction != null)
            {
                entry.DirectAction();
            }
            else if (entry.Command != null && entry.Command.CanExecute(entry.Parameter))
            {
                entry.Command.Execute(entry.Parameter);
            }
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter(SearchBox.Text);
        }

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
            else if (e.Key == Key.Down)
            {
                if (CommandList.Items.Count > 0)
                {
                    var next = Math.Min(CommandList.SelectedIndex + 1, CommandList.Items.Count - 1);
                    CommandList.SelectedIndex = next < 0 ? 0 : next;
                    CommandList.ScrollIntoView(CommandList.SelectedItem);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                if (CommandList.Items.Count > 0)
                {
                    var prev = Math.Max(CommandList.SelectedIndex - 1, 0);
                    CommandList.SelectedIndex = prev;
                    CommandList.ScrollIntoView(CommandList.SelectedItem);
                }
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

        private void CommandList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            ExecuteSelected();
        }
    }
}
