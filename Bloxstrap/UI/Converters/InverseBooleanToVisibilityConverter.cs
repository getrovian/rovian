using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Bloxstrap.UI.Converters
{
    /// <summary>
    /// Visible when the bound bool is false. Used for paired add/remove actions.
    /// </summary>
    public class InverseBooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is bool flag && flag ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is Visibility visibility && visibility != Visibility.Visible;
        }
    }
}
