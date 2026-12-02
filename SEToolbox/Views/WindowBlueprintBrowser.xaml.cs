namespace SEToolbox.Views
{
    using System.Windows;

    public partial class WindowBlueprintBrowser : Window
    {
        public WindowBlueprintBrowser()
        {
            InitializeComponent();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
    }
}
