namespace SEToolbox.Support
{
    using System;
    using System.Linq;
    using System.Windows;
    using Wpf.Ui.Appearance;
    using Wpf.Ui.Controls;

    public static class ThemeManager
    {
        private const string DarkThemeUri = "pack://application:,,,/SEToolbox;component/Themes/DarkTheme.xaml";
        public static bool IsDarkThemeEnabled { get; private set; } = true;

        public static void SetDarkTheme(bool enabled)
        {
            IsDarkThemeEnabled = enabled;
            if (Application.Current == null)
                return;

            ApplicationThemeManager.Apply(
                enabled ? ApplicationTheme.Dark : ApplicationTheme.Light,
                WindowBackdropType.Mica,
                updateAccent: true);

            // Remove legacy override dictionary if present so WPF-UI Fluent resources take full effect
            var legacy = Application.Current.Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source != null && string.Equals(d.Source.OriginalString, DarkThemeUri, StringComparison.OrdinalIgnoreCase));
            if (legacy != null)
                Application.Current.Resources.MergedDictionaries.Remove(legacy);
        }
    }
}
