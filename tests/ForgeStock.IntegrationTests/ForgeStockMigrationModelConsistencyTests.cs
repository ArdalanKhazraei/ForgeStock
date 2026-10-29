using ForgeStock.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ForgeStock.IntegrationTests;

public sealed class ForgeStockMigrationModelConsistencyTests
{
    [Fact]
    public void CurrentModel_MatchesLatestMigrationSnapshot()
    {
        var options =
            new DbContextOptionsBuilder<ForgeStockDbContext>()
                .UseNpgsql(
                    "Host=localhost;Database=forgestock_test;" +
                    "Username=test;Password=test")
                .Options;

        using var db = new ForgeStockDbContext(options);

        var migrationsAssembly =
            db.GetService<IMigrationsAssembly>();

        var snapshot = migrationsAssembly.ModelSnapshot;

        Assert.NotNull(snapshot);

        var runtimeInitializer =
            db.GetService<IModelRuntimeInitializer>();

        var snapshotModel = runtimeInitializer.Initialize(
            snapshot.Model,
            designTime: true);

        var currentModel =
            db.GetService<IDesignTimeModel>().Model;

        var modelDiffer =
            db.GetService<IMigrationsModelDiffer>();

        var differences = modelDiffer.GetDifferences(
            snapshotModel.GetRelationalModel(),
            currentModel.GetRelationalModel());

        Assert.Empty(differences);
    }
}
