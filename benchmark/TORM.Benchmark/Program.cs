using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;

using TUtility;

namespace ThingsGatewayRuntime.Benchmark
{
    internal class Program
    {
        static async Task Main(string[] args)
        {

            ConsoleAction consoleAction = new();



            consoleAction.Add("1", "通过性测试", async () =>
            {
                OrmBenchmark ormBenchmark = new();
                await ormBenchmark.Setup().ConfigureAwait(false);

                await ormBenchmark.TORM_InsertBatch_10000().ConfigureAwait(false);
                await ormBenchmark.TORM_InsertBatch_50000().ConfigureAwait(false);
                await ormBenchmark.TORM_BulkInsert_10000().ConfigureAwait(false);
                await ormBenchmark.TORM_BulkInsert_50000().ConfigureAwait(false);
                await ormBenchmark.TORM_GetList().ConfigureAwait(false);
                await ormBenchmark.TORM_UpdateBatch_1000().ConfigureAwait(false);
                await ormBenchmark.TORM_BulkUpdate_50000().ConfigureAwait(false);
                await ormBenchmark.TORM_SaveBatchUpsert_1000().ConfigureAwait(false);
                await ormBenchmark.TORM_SaveBatch_1000().ConfigureAwait(false);
                await ormBenchmark.TORM_SaveBulk_50000().ConfigureAwait(false);
                await ormBenchmark.TORM_DeleteBatch_10000().ConfigureAwait(false);

                await ormBenchmark.SqlSugar_InsertBatch_10000().ConfigureAwait(false);
                await ormBenchmark.SqlSugar_InsertBatch_50000().ConfigureAwait(false);
                await ormBenchmark.SqlSugar_BulkInsert_10000().ConfigureAwait(false);
                await ormBenchmark.SqlSugar_BulkInsert_50000().ConfigureAwait(false);
                await ormBenchmark.SqlSugar_GetList().ConfigureAwait(false);
                await ormBenchmark.SqlSugar_UpdateBatch_1000().ConfigureAwait(false);
                await ormBenchmark.SqlSugar_BulkUpdate_50000().ConfigureAwait(false);
                await ormBenchmark.SqlSugar_SaveBatch_1000().ConfigureAwait(false);
                await ormBenchmark.SqlSugar_SaveBulk_50000().ConfigureAwait(false);
                await ormBenchmark.SqlSugar_DeleteBatch_10000().ConfigureAwait(false);

                await ormBenchmark.FreeSql_InsertBatch_10000().ConfigureAwait(false);
                await ormBenchmark.FreeSql_InsertBatch_50000().ConfigureAwait(false);
                await ormBenchmark.FreeSql_BulkInsert_10000().ConfigureAwait(false);
                await ormBenchmark.FreeSql_BulkInsert_50000().ConfigureAwait(false);
                await ormBenchmark.FreeSql_GetList().ConfigureAwait(false);
                await ormBenchmark.FreeSql_UpdateBatch_1000().ConfigureAwait(false);
                await ormBenchmark.FreeSql_BulkUpdate_50000().ConfigureAwait(false);
                await ormBenchmark.FreeSql_SaveBatch_1000().ConfigureAwait(false);
                await ormBenchmark.FreeSql_SaveBulk_50000().ConfigureAwait(false);
                await ormBenchmark.FreeSql_DeleteBatch_10000().ConfigureAwait(false);

                ormBenchmark.Cleanup();
            });

            consoleAction.Add("0", "BenchmarkSwitcher", () =>
            {
                var summary = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, BenchmarkDotNet.Configs.DefaultConfig.Instance.WithOptions(ConfigOptions.DisableOptimizationsValidator));
            });

            await consoleAction.RunCommandLineAsync().ConfigureAwait(false);
            Console.Read();



        }
    }
}
