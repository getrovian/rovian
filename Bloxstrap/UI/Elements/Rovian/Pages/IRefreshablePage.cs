namespace Bloxstrap.UI.Elements.Rovian.Pages
{
    /// <summary>
    /// Implemented by pages that reload data each time they are shown.
    /// </summary>
    public interface IRefreshablePage
    {
        Task RefreshAsync();
    }
}
