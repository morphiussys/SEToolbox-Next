using System;
using System.Threading.Tasks;
using System.Windows;

namespace SEToolbox.Studio
{
    public partial class App : Application
    {
        static App()
        {
            FrameworkCompatibilityPreferences.KeepTextBoxDisplaySynchronizedWithTextProperty = false;
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var splash = new SplashWindow();
            splash.Show();

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;

            await Task.Delay(1200);
            mainWindow.Show();
            splash.Close();
        }
    }
}
