using System;
using System.Windows;
using SEToolbox.Core.Kernel;
using SEToolbox.Studio.ViewModels;
using Wpf.Ui.Controls;

namespace SEToolbox.Studio
{
    public partial class SettingsWindow : FluentWindow
    {
        private readonly StudioViewModel _vm;

        public SettingsWindow(StudioViewModel viewModel)
        {
            InitializeComponent();
            _vm = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            BinPathBox.Text = SeKernelHost.GameBinPath ?? string.Empty;
            ContentPathBox.Text = SeKernelHost.ContentPath ?? string.Empty;
            UserDataPathBox.Text = SeKernelHost.UserDataPath ?? string.Empty;
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            await _vm.SaveAndReloadSettingsAsync(BinPathBox.Text, ContentPathBox.Text, UserDataPathBox.Text);
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
    }
}
