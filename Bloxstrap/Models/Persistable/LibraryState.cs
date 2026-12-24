using System.Collections.ObjectModel;

namespace Bloxstrap.Models.Persistable
{
    /// <summary>
    /// Persisted contents of Library.json.
    /// </summary>
    public class LibraryState
    {
        public ObservableCollection<LibraryEntry> Entries { get; set; } = new();
    }
}
