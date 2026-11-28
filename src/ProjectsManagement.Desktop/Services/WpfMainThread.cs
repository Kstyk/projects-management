using System.Windows;
using ProjectsManagement.Remote;

namespace ProjectsManagement.Desktop.Services;

/// <summary>Runs agent requests on the WPF UI thread.</summary>
public sealed class WpfMainThread : IMainThread
{
    public Task<T> RunAsync<T>(Func<Task<T>> action) =>
        Application.Current.Dispatcher.InvokeAsync(action).Task.Unwrap();
}
