namespace P5RAccessInstaller;

/// <summary>What the install steps ask of the window — callable from the worker thread.</summary>
public interface IUserInteraction
{
    void Log(string line);
    bool AskYesNo(string title, string question);
    void Error(string title, string message);
    string? BrowseForFile(string title, string filter);
    void Progress(string what, int percent);
}
