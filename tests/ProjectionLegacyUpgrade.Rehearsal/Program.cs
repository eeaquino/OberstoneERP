using OberstoneERP.Tests;
var test = new ProjectionLegacyUpgradeTests();
var selected = args.Length == 0 ? "model" : args[0];
switch (selected)
{
    case "model": test.UpgradeGuardRejectsApplicationOrAmbiguousNamesBeforeConnecting(); test.ProviderModelDiffIsOnlyDeclaredSyntheticEpochUpgradeNoBusinessDestruction(); break;
    case "SqlServer": await test.SqlServerSyntheticExistingRowsEpochUpgrade(); break;
    case "PostgreSql": await test.PostgreSqlSyntheticExistingRowsEpochUpgrade(); break;
    case "MySql": await test.MySqlSyntheticExistingRowsEpochUpgrade(); break;
    default: throw new InvalidOperationException("Choose model, SqlServer, PostgreSql or MySql only.");
}
Console.WriteLine("PASS test-only synthetic existing-row epoch rehearsal: " + selected);
