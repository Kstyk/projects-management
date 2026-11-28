using CommunityToolkit.Mvvm.ComponentModel;
using ProjectsManagement.Desktop.Localization;
using ProjectsManagement.Remote;

namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>Form data for the "Add computer" dialog.</summary>
public partial class AddMachineViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Address { get; set; } = "";

    [ObservableProperty]
    public partial string Code { get; set; } = "";

    public Uri? AgentUrl => AgentAddress.Parse(Address);

    /// <returns>A message describing the first problem, or <c>null</c> when the form is valid.</returns>
    public string? Validate()
    {
        if (AgentUrl is null)
        {
            return Strings.Validation_AddressInvalid;
        }

        var code = Code.Trim();
        if (code.Length != 6 || !code.All(char.IsAsciiDigit))
        {
            return Strings.Validation_CodeInvalid;
        }

        return null;
    }
}
