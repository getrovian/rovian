using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Bloxstrap.UI.Elements.Rovian
{
    /// <summary>
    /// A lightweight virtualizing wrap panel for the experience card grids.
    /// Only cards in (and one row around) the viewport are realized; cards that
    /// scroll out of view are removed, so their visuals and images can be released.
    /// Use it as the ItemsPanel of an ItemsControl inside a ScrollViewer with
    /// CanContentScroll="True".
    /// </summary>
    public class VirtualizingWrapPanel : VirtualizingPanel, IScrollInfo
    {
        // Two extra rows above and below the viewport keep the scroll smooth.
        private const int BufferRows = 2;
        private const double LineStep = 48;
        private const double MouseWheelStep = 120;

        private Size _extent;
        private Size _viewport;
        private Point _offset;
        private int _itemsPerRow = 1;

        public static readonly DependencyProperty ItemWidthProperty = DependencyProperty.Register(
            nameof(ItemWidth),
            typeof(double),
            typeof(VirtualizingWrapPanel),
            new FrameworkPropertyMetadata(244.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public static readonly DependencyProperty ItemHeightProperty = DependencyProperty.Register(
            nameof(ItemHeight),
            typeof(double),
            typeof(VirtualizingWrapPanel),
            new FrameworkPropertyMetadata(264.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double ItemWidth
        {
            get => (double)GetValue(ItemWidthProperty);
            set => SetValue(ItemWidthProperty, value);
        }

        public double ItemHeight
        {
            get => (double)GetValue(ItemHeightProperty);
            set => SetValue(ItemHeightProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var itemsControl = ItemsControl.GetItemsOwner(this);
            int itemCount = itemsControl?.Items.Count ?? 0;

            double viewportWidth = double.IsInfinity(availableSize.Width) || double.IsNaN(availableSize.Width)
                ? Math.Max(ActualWidth, 1)
                : availableSize.Width;

            double viewportHeight = double.IsInfinity(availableSize.Height) || double.IsNaN(availableSize.Height)
                ? Math.Max(ActualHeight, 1)
                : availableSize.Height;

            viewportWidth = Math.Max(viewportWidth, 1);
            viewportHeight = Math.Max(viewportHeight, 1);

            UpdateScrollInfo(new Size(viewportWidth, viewportHeight), itemCount);

            if (itemCount == 0)
            {
                CleanupItems(0, -1);
                return new Size(viewportWidth, viewportHeight);
            }

            double itemHeight = Math.Max(ItemHeight, 1);
            int firstRow = Math.Max(0, (int)Math.Floor(_offset.Y / itemHeight) - BufferRows);
            int lastRow = (int)Math.Ceiling((_offset.Y + viewportHeight) / itemHeight) - 1 + BufferRows;

            if (lastRow < firstRow)
                lastRow = firstRow;

            int firstIndex = firstRow * _itemsPerRow;
            int lastIndex = Math.Min(itemCount - 1, (lastRow + 1) * _itemsPerRow - 1);

            if (firstIndex > lastIndex)
            {
                CleanupItems(0, -1);
                return new Size(viewportWidth, viewportHeight);
            }

            CleanupItems(firstIndex, lastIndex);
            RealizeItems(firstIndex, lastIndex);

            return new Size(viewportWidth, viewportHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var generator = ItemContainerGenerator;
            double itemWidth = Math.Max(ItemWidth, 1);
            double itemHeight = Math.Max(ItemHeight, 1);
            double offsetY = _offset.Y;

            for (int i = 0; i < InternalChildren.Count; i++)
            {
                if (InternalChildren[i] is not UIElement child)
                    continue;

                int itemIndex = generator.IndexFromGeneratorPosition(new GeneratorPosition(i, 0));

                if (itemIndex < 0)
                    continue;

                int row = itemIndex / _itemsPerRow;
                int column = itemIndex % _itemsPerRow;

                // Card positions are in content coordinates, so the scroll offset
                // must be subtracted to place them in the viewport.
                child.Arrange(new Rect(column * itemWidth, row * itemHeight - offsetY, itemWidth, itemHeight));
            }

            return finalSize;
        }

        protected override void OnItemsChanged(object sender, ItemsChangedEventArgs args)
        {
            switch (args.Action)
            {
                case NotifyCollectionChangedAction.Remove:
                case NotifyCollectionChangedAction.Replace:
                    RemoveInternalChildRange(args.Position.Index, args.ItemUICount);
                    break;
                case NotifyCollectionChangedAction.Move:
                    RemoveInternalChildRange(args.OldPosition.Index, args.ItemUICount);
                    break;
                case NotifyCollectionChangedAction.Reset:
                    RemoveInternalChildRange(0, InternalChildren.Count);
                    break;
            }

            InvalidateMeasure();
        }

        protected override void BringIndexIntoView(int index)
        {
            if (index < 0 || _itemsPerRow <= 0)
                return;

            double itemHeight = Math.Max(ItemHeight, 1);
            int row = index / _itemsPerRow;
            double top = row * itemHeight;
            double bottom = top + itemHeight;

            if (top < _offset.Y)
                SetVerticalOffset(top);
            else if (bottom > _offset.Y + _viewport.Height)
                SetVerticalOffset(bottom - _viewport.Height);
        }

        private void UpdateScrollInfo(Size viewport, int itemCount)
        {
            double itemWidth = Math.Max(ItemWidth, 1);
            double itemHeight = Math.Max(ItemHeight, 1);

            int itemsPerRow = Math.Max(1, (int)Math.Floor(viewport.Width / itemWidth));
            int rows = itemCount == 0 ? 0 : (int)Math.Ceiling(itemCount / (double)itemsPerRow);
            double extentHeight = Math.Max(viewport.Height, rows * itemHeight);

            bool changed = _itemsPerRow != itemsPerRow
                || _viewport != viewport
                || _extent.Width != viewport.Width
                || _extent.Height != extentHeight;

            _itemsPerRow = itemsPerRow;
            _viewport = viewport;
            _extent = new Size(viewport.Width, extentHeight);

            double maxOffset = Math.Max(0, _extent.Height - _viewport.Height);
            double clampedOffset = Math.Min(Math.Max(0, _offset.Y), maxOffset);

            if (clampedOffset != _offset.Y)
            {
                _offset.Y = clampedOffset;
                changed = true;
            }

            if (changed)
                ScrollOwner?.InvalidateScrollInfo();
        }

        private void CleanupItems(int firstIndex, int lastIndex)
        {
            var generator = ItemContainerGenerator;
            var children = InternalChildren;

            for (int i = children.Count - 1; i >= 0; i--)
            {
                var position = new GeneratorPosition(i, 0);
                int itemIndex = generator.IndexFromGeneratorPosition(position);

                if (itemIndex < firstIndex || itemIndex > lastIndex)
                {
                    generator.Remove(position, 1);
                    RemoveInternalChildRange(i, 1);
                }
            }
        }

        private void RealizeItems(int firstIndex, int lastIndex)
        {
            if (lastIndex < firstIndex || InternalChildren is null)
                return;

            var generator = ItemContainerGenerator;
            var startPosition = generator.GeneratorPositionFromIndex(firstIndex);
            int childIndex = startPosition.Offset == 0 ? startPosition.Index : startPosition.Index + 1;
            var itemSize = new Size(Math.Max(ItemWidth, 1), Math.Max(ItemHeight, 1));

            using (generator.StartAt(startPosition, GeneratorDirection.Forward, true))
            {
                for (int itemIndex = firstIndex; itemIndex <= lastIndex; itemIndex++, childIndex++)
                {
                    if (generator.GenerateNext(out bool newlyRealized) is not UIElement child)
                        continue;

                    if (newlyRealized)
                    {
                        if (childIndex >= InternalChildren.Count)
                            AddInternalChild(child);
                        else
                            InsertInternalChild(childIndex, child);

                        generator.PrepareItemContainer(child);
                    }

                    child.Measure(itemSize);
                }
            }
        }

        #region IScrollInfo

        public bool CanHorizontallyScroll { get; set; }

        public bool CanVerticallyScroll { get; set; } = true;

        public double ExtentWidth => _extent.Width;

        public double ExtentHeight => _extent.Height;

        public double ViewportWidth => _viewport.Width;

        public double ViewportHeight => _viewport.Height;

        public double HorizontalOffset => _offset.X;

        public double VerticalOffset => _offset.Y;

        public ScrollViewer? ScrollOwner { get; set; }

        public void LineUp() => SetVerticalOffset(_offset.Y - LineStep);

        public void LineDown() => SetVerticalOffset(_offset.Y + LineStep);

        public void LineLeft() { }

        public void LineRight() { }

        public void PageUp() => SetVerticalOffset(_offset.Y - Math.Max(LineStep, _viewport.Height - LineStep));

        public void PageDown() => SetVerticalOffset(_offset.Y + Math.Max(LineStep, _viewport.Height - LineStep));

        public void PageLeft() { }

        public void PageRight() { }

        public void MouseWheelUp() => SetVerticalOffset(_offset.Y - MouseWheelStep);

        public void MouseWheelDown() => SetVerticalOffset(_offset.Y + MouseWheelStep);

        public void MouseWheelLeft() { }

        public void MouseWheelRight() { }

        public void SetHorizontalOffset(double offset)
        {
            _ = offset;
        }

        public void SetVerticalOffset(double offset)
        {
            double maxOffset = Math.Max(0, _extent.Height - _viewport.Height);
            double clamped = Math.Min(Math.Max(0, offset), maxOffset);

            if (Math.Abs(clamped - _offset.Y) < 0.01)
                return;

            _offset.Y = clamped;
            ScrollOwner?.InvalidateScrollInfo();
            InvalidateMeasure();
        }

        public Rect MakeVisible(Visual visual, Rect rectangle)
        {
            if (visual is not DependencyObject dependencyObject)
                return rectangle;

            DependencyObject? current = dependencyObject;
            UIElement? child = null;

            while (current is not null)
            {
                if (current is UIElement element && InternalChildren.Contains(element))
                {
                    child = element;
                    break;
                }

                current = VisualTreeHelper.GetParent(current);
            }

            if (child is null)
                return rectangle;

            int childIndex = InternalChildren.IndexOf(child);

            if (childIndex < 0)
                return rectangle;

            int itemIndex = ItemContainerGenerator.IndexFromGeneratorPosition(new GeneratorPosition(childIndex, 0));

            if (itemIndex < 0)
                return rectangle;

            double itemWidth = Math.Max(ItemWidth, 1);
            double itemHeight = Math.Max(ItemHeight, 1);
            int row = itemIndex / _itemsPerRow;
            int column = itemIndex % _itemsPerRow;

            Rect itemRect = new(column * itemWidth, row * itemHeight, itemWidth, itemHeight);
            Rect target = Rect.Union(itemRect, rectangle);

            if (target.Top < _offset.Y)
                SetVerticalOffset(target.Top);
            else if (target.Bottom > _offset.Y + _viewport.Height)
                SetVerticalOffset(target.Bottom - _viewport.Height);

            return rectangle;
        }

        #endregion
    }
}
