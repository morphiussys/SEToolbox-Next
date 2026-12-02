using System.Windows;

namespace SEToolbox.Studio
{
    public partial class App : Application
    {
        static App()
        {
            FrameworkCompatibilityPreferences.KeepTextBoxDisplaySynchronizedWithTextProperty = false;
        }
    }
}
