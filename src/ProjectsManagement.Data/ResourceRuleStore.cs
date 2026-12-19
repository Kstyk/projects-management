using Microsoft.EntityFrameworkCore;
using ProjectsManagement.Core.Resources;

namespace ProjectsManagement.Data;

/// <summary>Rules that set priority and memory settings of programs when they start. One rule per program.</summary>
public sealed class ResourceRuleStore(IDbContextFactory<AppDbContext> contextFactory)
{
    public async Task<List<ResourceRule>> GetAllAsync()
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        return await db.ResourceRules.AsNoTracking().OrderBy(rule => rule.ProcessName).ToListAsync();
    }

    /// <summary>Adds or replaces the rule for the rule's program.</summary>
    public async Task SaveAsync(ResourceRule rule)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        var existing = rule.Id != 0
            ? await db.ResourceRules.FindAsync(rule.Id)
            : await db.ResourceRules.FirstOrDefaultAsync(saved => saved.ProcessName == rule.ProcessName);

        if (existing is null)
        {
            db.ResourceRules.Add(new ResourceRule
            {
                ProcessName = rule.ProcessName,
                Priority = rule.Priority,
                EfficiencyMode = rule.EfficiencyMode,
                MemoryPriority = rule.MemoryPriority,
            });
        }
        else
        {
            existing.ProcessName = rule.ProcessName;
            existing.Priority = rule.Priority;
            existing.EfficiencyMode = rule.EfficiencyMode;
            existing.MemoryPriority = rule.MemoryPriority;
        }

        await db.SaveChangesAsync();
    }

    public async Task RemoveAsync(int ruleId)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await db.ResourceRules.Where(rule => rule.Id == ruleId).ExecuteDeleteAsync();
    }
}
