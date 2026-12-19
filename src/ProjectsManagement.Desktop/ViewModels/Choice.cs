namespace ProjectsManagement.Desktop.ViewModels;

/// <summary>An item of a dropdown: the value behind it and the text shown.</summary>
public sealed record Choice<T>(T Value, string Label);
