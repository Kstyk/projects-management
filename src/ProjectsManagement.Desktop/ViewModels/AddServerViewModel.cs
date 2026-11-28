using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Data.Remote;
using ProjectsManagement.Desktop.Localization;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>Form data for the "Add server" dialog. The password is set by the window (PasswordBox cannot bind).</summary>
public partial class AddServerViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string HostName { get; set; } = "";

    [ObservableProperty]
    public partial bool UseWinRM { get; set; } = true;

    /// <summary>Domain servers: connect as the signed-in Windows user, no password stored.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UseOtherAccount))]
    public partial bool UseMyAccount { get; set; } = true;

    public bool UseOtherAccount => !UseMyAccount;

    [ObservableProperty]
    public partial string UserName { get; set; } = "";

    public string Password { get; set; } = "";

    public ServerProtocol Protocol => UseWinRM ? ServerProtocol.WinRM : ServerProtocol.Dcom;

    public NetworkCredential? Credential => UseMyAccount ? null : ServerStore.ParseUserName(UserName.Trim(), Password);

    /// <returns>A message describing the first problem, or <c>null</c> when the form is valid.</returns>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(HostName) || HostName.Trim().Contains(' '))
        {
            return Strings.Validation_AddressInvalid;
        }

        if (!UseMyAccount && (string.IsNullOrWhiteSpace(UserName) || Password.Length == 0))
        {
            return Strings.Validation_LoginRequired;
        }

        return null;
    }
}
