using Microsoft.EntityFrameworkCore;
using ProjectsManagement.Core.OpenWindows;

namespace ProjectsManagement.Data;

/// <summary>Rules that name windows by program and title. They apply on every machine.</summary>
public sealed class WindowNameRuleStore(IDbContextFactory<AppDbContext> contextFactory)
{
    public async Task<List<WindowNameRule>> GetAllAsync()
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        return await db.WindowNameRules.AsNoTracking().OrderBy(rule => rule.Name).ThenBy(rule => rule.Id).ToListAsync();
    }

    /// <summary>Adds the rule when its <see cref="WindowNameRule.Id"/> is 0, otherwise updates it.</summary>
    public async Task SaveAsync(WindowNameRule rule)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        if (rule.Id == 0)
        {
            db.WindowNameRules.Add(rule);
        }
        else
        {
            db.WindowNameRules.Update(rule);
        }

        await db.SaveChangesAsync();
    }

    public async Task RemoveAsync(int ruleId)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await db.WindowNameRules.Where(rule => rule.Id == ruleId).ExecuteDeleteAsync();
    }
}
