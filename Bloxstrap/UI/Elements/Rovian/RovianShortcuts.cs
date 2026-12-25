using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

using Bloxstrap.UI.Elements.Rovian.Pages;

namespace Bloxstrap.UI.Elements.Rovian
{
    /// <summary>
    /// Keyboard shortcuts for the Rovian main window:
    /// Ctrl+F focuses search, Ctrl+1..4 switch pages, F5 refreshes the current page,
    /// Alt+Left goes back and F1 opens the About dialog.
    /// </summary>
    public static class RovianShortcuts
    {
        public static readonly DependencyProperty IsEnabledProperty =
            DependencyProperty.RegisterAttached("IsEnabled", typeof(bool), typeof(RovianShortcuts), new PropertyMetadata(false, OnIsEnabledChanged));

        public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);

        public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

        private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Window window)
                return;

            window.PreviewKeyDown -= OnPreviewKeyDown;

            if (e.NewValue is true)
                window.PreviewKeyDown += OnPreviewKeyDown;
        }

        private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (sender is not Window window || window != MainWindow.Current)
                return;

            switch (Keyboard.Modifiers)
            {
                case ModifierKeys.Control:
                    switch (e.Key)
                    {
                        case Key.F:
                            if (FocusSearch(window))
                                e.Handled = true;
                            break;
                        case Key.D1:
                        case Key.NumPad1:
                            Navigate(window, "home");
                            e.Handled = true;
                            break;
                        case Key.D2:
                        case Key.NumPad2:
                            Navigate(window, "library");
                            e.Handled = true;
                            break;
                        case Key.D3:
                        case Key.NumPad3:
                            Navigate(window, "discovery");
                            e.Handled = true;
                            break;
                        case Key.D4:
                        case Key.NumPad4:
                            Navigate(window, "settings");
                            e.Handled = true;
                            break;
                    }
                    break;

                case ModifierKeys.Alt:
                    if (e.Key == Key.System && e.SystemKey == Key.Left && window is MainWindow mainWindowAlt)
                    {
                        mainWindowAlt.GoBack();
                        e.Handled = true;
                    }
                    break;

                case ModifierKeys.None:
                    if (e.Key == Key.F5)
                    {
                        RefreshCurrentPage(window);
                        e.Handled = true;
                    }
                    else if (e.Key == Key.F1)
                    {
                        AboutDialog.Show(window);
                        e.Handled = true;
                    }
                    break;
            }
        }

        private static void Navigate(Window window, string key)
        {
            if (window is MainWindow mainWindow)
                mainWindow.Navigate(key);
        }

        private static bool FocusSearch(Window window)
        {
            if (window.FindName("SearchBox") is not TextBox searchBox || !searchBox.IsVisible)
                return false;

            searchBox.Focus();
            searchBox.SelectAll();
            return true;
        }

        private static void RefreshCurrentPage(Window window)
        {
            if (window.FindName("PageHost") is not ContentControl host)
                return;

            if (host.Content is IRefreshablePage page)
                _ = page.RefreshAsync();
        }
    }
}
