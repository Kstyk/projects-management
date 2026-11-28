using ProjectsManagement.Core.Projects;

namespace ProjectsManagement.Core.Tests;

public class ProjectLineTests
{
    [Theory]
    [InlineData("Payments API", "API")]       // an acronym in the name wins
    [InlineData("CLI tools", "CLI")]
    [InlineData("Shop frontend", "SHP")]      // first letter + next two consonants
    [InlineData("shop-frontend", "SHP")]
    [InlineData("Mobile app", "MBL")]
    [InlineData("Go", "GO")]                  // short names are used as they are
    [InlineData("aeiou", "AEI")]              // not enough consonants: first three letters
    [InlineData("!!!", "?")]
    public void Generates_a_short_code_from_the_name(string name, string expected)
    {
        Assert.Equal(expected, ProjectLine.CodeFor(name));
    }

    [Fact]
    public void Chosen_code_and_colour_override_the_generated_ones()
    {
        var project = new Project { Id = 3, Name = "Shop frontend", Path = @"C:\shop", Code = "WEB", ColorIndex = 0 };

        Assert.Equal("WEB", project.LineCode);
        Assert.Equal(ProjectLine.Palette[0], project.LineColor);
    }

    [Fact]
    public void Projects_added_one_after_another_get_different_colours()
    {
        var colours = Enumerable.Range(1, ProjectLine.Palette.Count)
            .Select(id => new Project { Id = id, Name = "x", Path = "x" }.LineColor);

        Assert.Equal(ProjectLine.Palette.Count, colours.Distinct().Count());
    }
}
