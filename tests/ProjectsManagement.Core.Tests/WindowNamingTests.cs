using ProjectsManagement.Core.OpenWindows;

namespace ProjectsManagement.Core.Tests;

public sealed class WindowNamingTests
{
    private static WindowNameRule Rule(int id, string? process, string text, string name) =>
        new() { Id = id, ProcessName = process, TitleContains = text, Name = name };

    [Fact]
    public void Rule_matches_program_name_and_title_text_ignoring_case()
    {
        var rule = Rule(1, "chrome", "gmail", "Work");

        Assert.True(rule.Matches("Chrome", "Inbox - Gmail - Google Chrome"));
        Assert.False(rule.Matches("msedge", "Inbox - Gmail - Microsoft Edge"));
        Assert.False(rule.Matches("chrome", "YouTube - Google Chrome"));
    }

    [Fact]
    public void Rule_without_program_matches_any_program()
    {
        Assert.True(Rule(1, null, "Gmail", "Mail").Matches("firefox", "Gmail — Mozilla Firefox"));
    }

    [Fact]
    public void Rule_for_a_program_beats_a_rule_for_any_program_then_longer_text_wins()
    {
        WindowNameRule[] rules =
        [
            Rule(1, null, "Gmail", "Any mail"),
            Rule(2, "chrome", "Gmail", "Chrome mail"),
            Rule(3, "chrome", "Gmail - Work", "Work mail"),
        ];

        Assert.Equal("Work mail", WindowNaming.FindRule(rules, "chrome", "Inbox - Gmail - Work")?.Name);
        Assert.Equal("Chrome mail", WindowNaming.FindRule(rules, "chrome", "Inbox - Gmail")?.Name);
        Assert.Equal("Any mail", WindowNaming.FindRule(rules, "firefox", "Gmail")?.Name);
        Assert.Null(WindowNaming.FindRule(rules, "chrome", "YouTube"));
    }
}
