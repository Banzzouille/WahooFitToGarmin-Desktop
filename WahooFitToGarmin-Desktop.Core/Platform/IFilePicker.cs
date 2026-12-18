namespace WahooFitToGarmin_Desktop.Core.Platform
{
    /// <summary>
    /// Asks the user to choose a file, using the host platform's own dialog.
    /// </summary>
    public interface IFilePicker
    {
        /// <summary>
        /// Returns the chosen path, or null when the user cancelled.
        /// </summary>
        Task<string?> PickFileAsync(string title);
    }
}
