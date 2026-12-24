using System.Collections.ObjectModel;
using System.Windows.Controls;

using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian
{
    /// <summary>
    /// Adds experience cards to the list a few at a time. Cards are never removed
    /// from the list again: the virtualizing panel unloads the images of cards that
    /// scroll off screen, while the cards stay in the list.
    /// </summary>
    public sealed class ExperienceListWindow
    {
        public const int DefaultBatchSize = 18;
        public const int LowEndBatchSize = 9;
        public const double LoadMoreThreshold = 360;

        /// <summary>Number of cards added per batch. Smaller in low-end mode.</summary>
        public int BatchSize => IsLowEndMode ? LowEndBatchSize : DefaultBatchSize;

        private static bool IsLowEndMode
        {
            get
            {
                try
                {
                    return App.Settings.Prop.LowEndMode;
                }
                catch
                {
                    return false;
                }
            }
        }

        private readonly ObservableCollection<ExperienceViewModel> _items;
        private readonly ScrollViewer? _scroller;
        private readonly Func<int, ExperienceViewModel> _factory;

        private int _poolCount;
        private bool _adjusting;

        public ExperienceListWindow(
            ObservableCollection<ExperienceViewModel> items,
            ScrollViewer? scroller,
            Func<int, ExperienceViewModel> factory)
        {
            _items = items;
            _scroller = scroller;
            _factory = factory;
        }

        /// <summary>Index after the last item in the source pool that is in the list.</summary>
        public int EndIndex => _items.Count;

        /// <summary>True when the source pool has items that are not in the list yet.</summary>
        public bool HasMoreContent => _items.Count < _poolCount;

        /// <summary>Updates the size of the source pool, for example after a new search page arrives.</summary>
        public void SetPoolCount(int poolCount) => _poolCount = Math.Max(0, poolCount);

        /// <summary>Clears the list, starts at the first pool item and loads the first batch.</summary>
        public void Reset(int poolCount)
        {
            _adjusting = true;

            try
            {
                _poolCount = Math.Max(0, poolCount);
                _items.Clear();

                if (_poolCount > 0)
                {
                    AppendBatch();
                    _scroller?.ScrollToTop();
                }
            }
            finally
            {
                _adjusting = false;
            }
        }

        /// <summary>Adds up to one batch of items at the end of the list.</summary>
        public int AppendBatch()
        {
            int added = 0;

            while (added < BatchSize && _items.Count < _poolCount)
            {
                _items.Add(_factory(_items.Count));
                added++;
            }

            return added;
        }
    }
}
