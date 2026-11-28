using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectsManagement.Core.Projects;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Data;

namespace ProjectsManagement.Core.Tests;

public sealed class ProjectTransferServiceTests : IDisposable
{
    // An in-memory SQLite database lives as long as its connection stays open.
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public ProjectTransferServiceTests()
    {
        _connection.Open();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Export_then_import_on_another_computer_restores_projects_and_commands()
    {
        await using var sourceConnection = new SqliteConnection("Data Source=:memory:");
        var source = await CreateRepositoryAsync(sourceConnection);
        await source.AddAsync(new Project
        {
            Name = "Shop",
            Path = @"C:\Code\shop",
            Tags = ["work", "react"],
            IsFavorite = true,
            Commands = [new ProjectCommand { Name = "Dev", CommandText = "npm run dev", Shell = ShellKind.GitBash }],
        });

        using var file = new MemoryStream();
        await new ProjectTransferService(source).ExportAsync(file);
        file.Position = 0;

        var target = await CreateRepositoryAsync(_connection);
        var result = await new ProjectTransferService(target).ImportAsync(file);

        Assert.Equal(new ImportResult(Added: 1, Skipped: 0), result);

        var imported = Assert.Single(await target.GetAllAsync());
        Assert.Equal("Shop", imported.Name);
        Assert.Equal(["work", "react"], imported.Tags);
        Assert.True(imported.IsFavorite);

        var command = Assert.Single(imported.Commands);
        Assert.Equal("npm run dev", command.CommandText);
        Assert.Equal(ShellKind.GitBash, command.Shell);
    }

    [Fact]
    public async Task Importing_the_same_file_twice_does_not_create_duplicates()
    {
        var repository = await CreateRepositoryAsync(_connection);
        await repository.AddAsync(new Project { Name = "Api", Path = @"C:\Code\api" });

        using var file = new MemoryStream();
        var transfer = new ProjectTransferService(repository);
        await transfer.ExportAsync(file);

        file.Position = 0;
        var result = await transfer.ImportAsync(file);

        Assert.Equal(new ImportResult(Added: 0, Skipped: 1), result);
        Assert.Single(await repository.GetAllAsync());
    }

    [Fact]
    public async Task Rejects_files_from_a_newer_app_version()
    {
        var repository = await CreateRepositoryAsync(_connection);
        using var file = new MemoryStream("""{ "formatVersion": 99, "projects": [] }"""u8.ToArray());

        await Assert.ThrowsAsync<UnsupportedExportFormatException>(() => new ProjectTransferService(repository).ImportAsync(file));
    }

    private static async Task<ProjectRepository> CreateRepositoryAsync(SqliteConnection connection)
    {
        if (connection.State != System.Data.ConnectionState.Open)
        {
            connection.Open();
        }

        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        var factory = new TestContextFactory(options);

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.MigrateAsync();
        }

        return new ProjectRepository(factory);
    }

    private sealed class TestContextFactory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);
    }
}
