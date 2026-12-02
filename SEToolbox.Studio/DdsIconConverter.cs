using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media;
using SEToolbox.Core.Kernel;
using SEToolbox.ImageLibrary;

namespace SEToolbox.Studio
{
    public sealed class DdsIconConverter : IValueConverter
    {
        private static readonly ConcurrentDictionary<string, ImageSource> Cache =
            new ConcurrentDictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var path = value as string;
            if (string.IsNullOrWhiteSpace(path))
                return null;

            if (Cache.TryGetValue(path, out var cached))
                return cached;

            try
            {
                var bytes = SeKernelHost.ReadContentBytes(path);
                if (bytes == null || bytes.Length == 0)
                    return null;

                using (var ms = new MemoryStream(bytes))
                {
                    var img = ImageTextureUtil.CreateImage(ms, 0, 24, 24, false);
                    if (img != null && img.CanFreeze)
                        img.Freeze();
                    Cache[path] = img;
                    return img;
                }
            }
            catch
            {
                return null;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
