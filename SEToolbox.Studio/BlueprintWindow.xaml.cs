using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using SEToolbox.Studio.ViewModels;
using Wpf.Ui.Controls;

namespace SEToolbox.Studio
{
    public sealed class ThumbnailPathConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var path = value as string;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return null;

            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.DecodePixelWidth = 72;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    public partial class BlueprintWindow : FluentWindow
    {
        public BlueprintWindow(StudioViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            Loaded += (_, __) => SearchBox.Focus();
        }

        private void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as StudioViewModel;
            if (vm != null && vm.ImportBlueprintCommand.CanExecute(null))
                Close();
        }

        private void ListView_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var vm = DataContext as StudioViewModel;
            if (vm != null && vm.ImportBlueprintCommand.CanExecute(null))
            {
                vm.ImportBlueprintCommand.Execute(null);
                Close();
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
