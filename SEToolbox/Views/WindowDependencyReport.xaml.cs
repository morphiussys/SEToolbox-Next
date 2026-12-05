namespace SEToolbox.Views
{
    using System.Windows;

    public partial class WindowDependencyReport : Window
    {
        public WindowDependencyReport()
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
