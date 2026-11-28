namespace ProjectsManagement.Remote;

/// <summary>
/// Runs work on the app's UI thread. The agent receives requests on background threads,
/// but some Windows APIs (virtual desktops) only work on the UI thread.
/// </summary>
public interface IMainThread
{
    Task<T> RunAsync<T>(Func<Task<T>> action);
}
