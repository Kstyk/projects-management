using ProjectsManagement.Remote;

namespace ProjectsManagement.Core.Tests;

public class AgentDiscoveryTests
{
    [Fact]
    public async Task A_running_agent_answers_with_its_name_and_port()
    {
        using var responder = AgentDiscovery.StartResponder(() => 47999);

        var found = await AgentDiscovery.FindAsync(TimeSpan.FromSeconds(1.5), includeThisComputer: true);

        var agent = Assert.Single(found, agent => agent.Name == Environment.MachineName);
        Assert.Equal(47999, agent.Port);
    }

    [Fact]
    public async Task This_computer_is_left_out_by_default()
    {
        using var responder = AgentDiscovery.StartResponder(() => 47999);

        var found = await AgentDiscovery.FindAsync(TimeSpan.FromSeconds(1));

        Assert.DoesNotContain(found, agent => agent.Name == Environment.MachineName);
    }
}
