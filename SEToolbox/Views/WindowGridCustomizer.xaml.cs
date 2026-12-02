namespace SEToolbox.Views
{
    using System.Windows;

    public partial class WindowGridCustomizer : Window
    {
        public WindowGridCustomizer()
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
