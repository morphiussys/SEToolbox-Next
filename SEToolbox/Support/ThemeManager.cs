namespace SEToolbox.Support
{
    using System;
    using System.Linq;
    using System.Windows;
    using Wpf.Ui.Appearance;

    public static class ThemeManager
    {
        private const string DarkThemeUri = "pack://application:,,,/SEToolbox;component/Themes/DarkTheme.xaml";
        public static bool IsDarkThemeEnabled { get; private set; }

        public static void SetDarkTheme(bool enabled)
        {
            IsDarkThemeEnabled = enabled;
            var app = Application.Current;
            if (app == null)
                return;

            var existing = app.Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source != null && string.Equals(d.Source.OriginalString, DarkThemeUri, StringComparison.OrdinalIgnoreCase));

            if (enabled)
            {
                if (existing == null)
                {
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary
                    {
                        Source = new Uri(DarkThemeUri, UriKind.Absolute),
                    });
                }
                ApplicationThemeManager.Apply(ApplicationTheme.Dark, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
                ApplicationAccentColorManager.Apply(System.Windows.Media.Color.FromRgb(245, 158, 11), ApplicationTheme.Dark);
            }
            else
            {
                if (existing != null)
                    app.Resources.MergedDictionaries.Remove(existing);
                ApplicationThemeManager.Apply(ApplicationTheme.Light, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
            }
        }
    }
}
