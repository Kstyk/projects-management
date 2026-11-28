using System.Windows;

namespace ProjectsManagement.Desktop.Views;

/// <summary>A small dialog asking for one piece of text, e.g. a message to send.</summary>
public partial class TextPromptWindow
{
    public TextPromptWindow(string title, string label)
    {
        InitializeComponent();

        Title = title;
        TitleBar.Title = title;
        LabelText.Text = label;
        Loaded += (_, _) => InputBox.Focus();
    }

    public string Text => InputBox.Text;

    private void OnOkClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
