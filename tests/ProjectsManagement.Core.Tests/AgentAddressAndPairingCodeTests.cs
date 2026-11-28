using Microsoft.Extensions.Time.Testing;
using ProjectsManagement.Remote;

namespace ProjectsManagement.Core.Tests;

public class AgentAddressTests
{
    [Theory]
    [InlineData("laptop", "https://laptop:47800/")]
    [InlineData("192.168.1.20", "https://192.168.1.20:47800/")]
    [InlineData("laptop:5000", "https://laptop:5000/")]
    [InlineData("https://dev-box:6000", "https://dev-box:6000/")]
    [InlineData("  laptop  ", "https://laptop:47800/")]
    public void Builds_the_agent_url_from_what_the_user_typed(string input, string expected)
    {
        Assert.Equal(expected, AgentAddress.Parse(input)?.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("http://laptop")]
    [InlineData("not a host")]
    public void Rejects_unusable_addresses(string input)
    {
        Assert.Null(AgentAddress.Parse(input));
    }
}

public class PairingCodesTests
{
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void Code_expires()
    {
        var codes = new PairingCodes(_time);
        var code = codes.CreateCode();

        _time.Advance(PairingCodes.Lifetime + TimeSpan.FromSeconds(1));

        Assert.False(codes.TryUse(code));
    }

    [Fact]
    public void Too_many_wrong_guesses_invalidate_the_code()
    {
        var codes = new PairingCodes(_time);
        var code = codes.CreateCode();
        var wrong = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < PairingCodes.MaxFailedAttempts; i++)
        {
            codes.TryUse(wrong);
        }

        Assert.False(codes.TryUse(code));
    }
}
