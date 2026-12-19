using System.Windows;

namespace ProjectsManagement.Desktop.Views;

/// <summary>A small dialog asking for one piece of text, e.g. a message to send.</summary>
public partial class TextPromptWindow
{
    /// <param name="confirmText">Text of the OK button.</param>
    /// <param name="initialText">Text already in the box, selected so typing replaces it.</param>
    /// <param name="isMultiline">Allow several lines (Enter adds a line instead of confirming).</param>
    public TextPromptWindow(string title, string label, string confirmText, string initialText = "", bool isMultiline = true)
    {
        InitializeComponent();

        Title = title;
        TitleBar.Title = title;
        LabelText.Text = label;
        OkButton.Content = confirmText;
        InputBox.Text = initialText;

        if (!isMultiline)
        {
            InputBox.AcceptsReturn = false;
            InputBox.TextWrapping = TextWrapping.NoWrap;
            InputBox.Height = double.NaN;
        }

        Loaded += (_, _) =>
        {
            InputBox.Focus();
            InputBox.SelectAll();
        };
    }

    public string Text => InputBox.Text;

    private void OnOkClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
