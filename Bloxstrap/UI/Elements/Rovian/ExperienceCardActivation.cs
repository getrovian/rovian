using System.Windows;
using System.Windows.Input;

using Bloxstrap.Services;
using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian
{
    /// <summary>
    /// Connects an experience card's visibility to its view model. While a card is
    /// loaded it keeps its image; when it is removed or recycled it releases the
    /// image and cancels any pending download.
    /// </summary>
    public static class ExperienceCardActivation
    {
        private sealed class State
        {
            public ExperienceViewModel? Bound;
        }

        public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(ExperienceCardActivation),
            new PropertyMetadata(false, OnIsEnabledChanged));

        private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
            "State",
            typeof(State),
            typeof(ExperienceCardActivation),
            new PropertyMetadata(null));

        public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

        public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

        private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not FrameworkElement element)
                return;

            if (e.NewValue is true)
            {
                var state = new State();
                element.SetValue(StateProperty, state);
                element.Loaded += OnLoaded;
                element.Unloaded += OnUnloaded;
                element.DataContextChanged += OnDataContextChanged;
                element.MouseLeftButtonDown += OnMouseLeftButtonDown;

                if (element.IsLoaded)
                    Attach(element, state);
            }
            else
            {
                Detach(element, element.GetValue(StateProperty) as State);
                element.ClearValue(StateProperty);
                element.Loaded -= OnLoaded;
                element.Unloaded -= OnUnloaded;
                element.DataContextChanged -= OnDataContextChanged;
                element.MouseLeftButtonDown -= OnMouseLeftButtonDown;
            }
        }

        /// <summary>Starts the experience when the optional double-click to play feature is on.</summary>
        private static void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2 || !OptionalFeatures.DoubleClickToPlay)
                return;

            if (sender is FrameworkElement element && element.DataContext is ExperienceViewModel viewModel && viewModel.PlayCommand.CanExecute(null))
            {
                viewModel.PlayCommand.Execute(null);
                e.Handled = true;
            }
        }

        private static void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement element)
                return;

            if (element.GetValue(StateProperty) is State state)
                Attach(element, state);
        }

        private static void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement element)
                return;

            Detach(element, element.GetValue(StateProperty) as State);
        }

        private static void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is not FrameworkElement element)
                return;

            if (element.GetValue(StateProperty) is not State state)
                return;

            Detach(element, state);

            if (element.IsLoaded)
                Attach(element, state);
        }

        private static void Attach(FrameworkElement element, State state)
        {
            if (state.Bound is not null)
                return;

            if (element.DataContext is not ExperienceViewModel viewModel)
                return;

            state.Bound = viewModel;
            viewModel.OnViewActivated();
        }

        private static void Detach(FrameworkElement element, State? state)
        {
            if (state?.Bound is null)
                return;

            var viewModel = state.Bound;
            state.Bound = null;
            viewModel.OnViewDeactivated();
        }
    }
}
