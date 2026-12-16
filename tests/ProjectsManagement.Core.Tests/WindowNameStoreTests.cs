using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectsManagement.Data;

namespace ProjectsManagement.Core.Tests;

public sealed class WindowNameStoreTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    // An in-memory SQLite database lives as long as its connection stays open.
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public WindowNameStoreTests()
    {
        _connection.Open();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Name_is_returned_only_for_the_same_window_on_the_same_machine()
    {
        var store = await CreateStoreAsync();
        await store.SetAsync("local", handle: 100, processId: 7, "Work", Now);

        var names = await store.LoadForWindowsAsync("local", [(100, 7), (200, 7)], Now);
        var otherMachine = await store.LoadForWindowsAsync("agent:1", [(100, 7)], Now);

        Assert.Equal("Work", names[(100, 7)]);
        Assert.False(names.ContainsKey((200, 7)));
        Assert.Empty(otherMachine);
    }

    [Fact]
    public async Task Empty_name_removes_it_and_a_new_name_replaces_the_old_one()
    {
        var store = await CreateStoreAsync();
        await store.SetAsync("local", 100, 7, "Work", Now);
        await store.SetAsync("local", 100, 7, "  Private ", Now);
        Assert.Equal("Private", (await store.LoadForWindowsAsync("local", [(100, 7)], Now))[(100, 7)]);

        await store.SetAsync("local", 100, 7, "", Now);
        Assert.Empty(await store.LoadForWindowsAsync("local", [(100, 7)], Now));
    }

    [Fact]
    public async Task Name_of_a_window_gone_for_long_is_forgotten_but_a_briefly_hidden_one_is_kept()
    {
        var store = await CreateStoreAsync();
        await store.SetAsync("local", 100, 7, "Hidden for an hour", Now);
        await store.SetAsync("local", 200, 8, "Closed long ago", Now.AddDays(-3));

        await store.LoadForWindowsAsync("local", [], Now.AddHours(1));
        var names = await store.LoadForWindowsAsync("local", [(100, 7), (200, 8)], Now.AddHours(1));

        Assert.Equal("Hidden for an hour", names[(100, 7)]);
        Assert.False(names.ContainsKey((200, 8)));
    }

    private async Task<WindowNameStore> CreateStoreAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        var factory = new TestContextFactory(options);

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.MigrateAsync();
        }

        return new WindowNameStore(factory);
    }

    private sealed class TestContextFactory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);
    }
}
