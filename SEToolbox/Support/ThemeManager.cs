namespace SEToolbox.Support
{
    using System;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Windows;
    using System.Windows.Interop;
    using Wpf.Ui.Appearance;
    using Wpf.Ui.Controls;

    public static class ThemeManager
    {
        private const string DarkThemeUri = "Themes/DarkTheme.xaml";
        public static bool IsDarkThemeEnabled { get; private set; } = true;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private static bool _hooked;

        public static void SetDarkTheme(bool enabled)
        {
            IsDarkThemeEnabled = enabled;
            var app = Application.Current;
            if (app == null)
                return;

            if (!_hooked)
            {
                _hooked = true;
                EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
                {
                    if (s is Window win)
                        ApplyTitleBarTheme(win, IsDarkThemeEnabled);
                }));
            }

            ApplicationThemeManager.Apply(
                enabled ? ApplicationTheme.Dark : ApplicationTheme.Light,
                WindowBackdropType.Mica,
                updateAccent: true);

            var merged = app.Resources.MergedDictionaries;
            var existing = merged.FirstOrDefault(d =>
                d.Source != null && d.Source.OriginalString.IndexOf(DarkThemeUri, StringComparison.OrdinalIgnoreCase) >= 0);

            if (enabled && existing == null)
            {
                merged.Add(new ResourceDictionary { Source = new Uri(DarkThemeUri, UriKind.Relative) });
            }
            else if (!enabled && existing != null)
            {
                merged.Remove(existing);
            }

            foreach (Window w in app.Windows)
                ApplyTitleBarTheme(w, enabled);
        }

        private static void ApplyTitleBarTheme(Window window, bool dark)
        {
            try
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero)
                    return;

                int useDark = dark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20, ref useDark, sizeof(int));
            }
            catch
            {
                // Ignore on older Windows builds that do not support DWMWA_USE_IMMERSIVE_DARK_MODE.
            }
        }
    }
}
