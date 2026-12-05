namespace SEToolbox.Views
{
    using System.Windows;

    public partial class WindowTrashCleaner : Window
    {
        public WindowTrashCleaner()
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
