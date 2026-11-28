using ProjectsManagement.Data;

namespace ProjectsManagement.Remote;

public static class AgentAddress
{
    /// <summary>
    /// Turns what a user types into the agent URL:
    /// <c>laptop</c>, <c>192.168.1.20</c>, <c>laptop:5000</c> or a full <c>https://</c> address.
    /// </summary>
    /// <returns><c>null</c> when the text is not a usable address.</returns>
    public static Uri? Parse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var text = input.Trim();
        if (!text.Contains("://", StringComparison.Ordinal))
        {
            text = "https://" + text;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(uri.Host))
        {
            return null;
        }

        var port = uri.IsDefaultPort ? AppSettings.DefaultAgentPort : uri.Port;
        return new UriBuilder(Uri.UriSchemeHttps, uri.Host, port).Uri;
    }
}
