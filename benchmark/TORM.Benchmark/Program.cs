using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;

using TUtility;

namespace TGateway.Benchmark
{
    internal class Program
    {
        /// <summary>支持直接命令行运行和通过性验证，同时保留交互式基准菜单。</summary>
        static async Task Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--smoke")
            {
                await RunSmokeTestsAsync().ConfigureAwait(false);
                return;
            }
            if (args.Length > 0)
            {
                RunBenchmarks(args);
                return;
            }

            ConsoleAction consoleAction = new();

            consoleAction.Add("1", "通过性测试", RunSmokeTestsAsync);
            consoleAction.Add("0", "BenchmarkSwitcher", () => RunBenchmarks(args));

            await consoleAction.RunCommandLineAsync().ConfigureAwait(false);
        }

        /// <summary>报告写入工作区临时目录，基准构建不打包依赖项目；第三方包的优化标记不阻止执行。</summary>
        private static void RunBenchmarks(string[] args, [System.Runtime.CompilerServices.CallerFilePath] string sourceFile = "")
        {
            var workspaceRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", "..", ".."));
            var config = DefaultConfig.Instance
                .WithOptions(ConfigOptions.DisableOptimizationsValidator)
                .WithArtifactsPath(Path.Combine(workspaceRoot, ".codex-temp", "orm-benchmark-results"))
                .AddJob(Job.Default.WithArguments([new MsBuildArgument("/p:GeneratePackageOnBuild=false")]).AsMutator());
            var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
            if (summaries.Any(summary => summary.HasCriticalValidationErrors || summary.Reports.Any(report => !report.Success)))
                throw new InvalidOperationException("One or more benchmarks failed validation or execution.");
        }

        /// <summary>逐个 ORM 验证查询物化和全部写入场景，每个写入连续执行两轮以检测残留状态。</summary>
        private static async Task RunSmokeTestsAsync()
        {
            await ValidateOrmAsync("TORM", b => b.SetupTorm(), b => b.TORM_GetList(), b =>
            [
                new("InsertBatch_10000", b.PrepareInsert10000, b.TORM_InsertBatch_10000),
                new("InsertBatch_50000", b.PrepareInsert50000, b.TORM_InsertBatch_50000),
                new("BulkInsert_10000", b.PrepareInsert10000, b.TORM_BulkInsert_10000),
                new("BulkInsert_50000", b.PrepareInsert50000, b.TORM_BulkInsert_50000),
                new("UpdateBatch_1000", b.PrepareUpdate1000, b.TORM_UpdateBatch_1000),
                new("BulkUpdate_50000", b.PrepareUpdate50000, b.TORM_BulkUpdate_50000),
                new("SaveBatch_1000", b.PrepareSave1000, b.TORM_SaveBatchUpsert_1000),
                new("SaveBulk_50000", b.PrepareSave50000, b.TORM_SaveBulk_50000),
                new("DeleteBatch_10000", b.PrepareDelete10000, b.TORM_DeleteBatch_10000)
            ]).ConfigureAwait(false);

            await ValidateOrmAsync("SqlSugar", b => b.SetupSqlSugar(), b => b.SqlSugar_GetList(), b =>
            [
                new("InsertBatch_10000", b.PrepareInsert10000, b.SqlSugar_InsertBatch_10000),
                new("InsertBatch_50000", b.PrepareInsert50000, b.SqlSugar_InsertBatch_50000),
                new("BulkInsert_10000", b.PrepareInsert10000, b.SqlSugar_BulkInsert_10000),
                new("BulkInsert_50000", b.PrepareInsert50000, b.SqlSugar_BulkInsert_50000),
                new("UpdateBatch_1000", b.PrepareUpdate1000, b.SqlSugar_UpdateBatch_1000),
                new("BulkUpdate_50000", b.PrepareUpdate50000, b.SqlSugar_BulkUpdate_50000),
                new("SaveBatch_1000", b.PrepareSave1000, b.SqlSugar_SaveBatch_1000),
                new("SaveBulk_50000", b.PrepareSave50000, b.SqlSugar_SaveBulk_50000),
                new("DeleteBatch_10000", b.PrepareDelete10000, b.SqlSugar_DeleteBatch_10000)
            ]).ConfigureAwait(false);

            await ValidateOrmAsync("FreeSql", b => b.SetupFreeSql(), b => b.FreeSql_GetList(), b =>
            [
                new("InsertBatch_10000", b.PrepareInsert10000, b.FreeSql_InsertBatch_10000),
                new("InsertBatch_50000", b.PrepareInsert50000, b.FreeSql_InsertBatch_50000),
                new("BulkInsert_10000", b.PrepareInsert10000, b.FreeSql_BulkInsert_10000),
                new("BulkInsert_50000", b.PrepareInsert50000, b.FreeSql_BulkInsert_50000),
                new("UpdateBatch_1000", b.PrepareUpdate1000, b.FreeSql_UpdateBatch_1000),
                new("BulkUpdate_50000", b.PrepareUpdate50000, b.FreeSql_BulkUpdate_50000),
                new("SaveBatch_1000", b.PrepareSave1000, b.FreeSql_SaveBatch_1000),
                new("SaveBulk_50000", b.PrepareSave50000, b.FreeSql_SaveBulk_50000),
                new("DeleteBatch_10000", b.PrepareDelete10000, b.FreeSql_DeleteBatch_10000)
            ]).ConfigureAwait(false);

            await ValidateOrmAsync("EFCore", b => b.SetupEfCore(), b => b.EFCore_GetList(), b =>
            [
                new("InsertBatch_10000", b.PrepareInsert10000, b.EFCore_InsertBatch_10000),
                new("InsertBatch_50000", b.PrepareInsert50000, b.EFCore_InsertBatch_50000),
                new("BulkInsert_10000", b.PrepareInsert10000, b.EFCore_BulkInsert_10000),
                new("BulkInsert_50000", b.PrepareInsert50000, b.EFCore_BulkInsert_50000),
                new("UpdateBatch_1000", b.PrepareUpdate1000, b.EFCore_UpdateBatch_1000),
                new("BulkUpdate_50000", b.PrepareUpdate50000, b.EFCore_BulkUpdate_50000),
                new("SaveBatch_1000", b.PrepareSave1000, b.EFCore_SaveBatch_1000),
                new("SaveBulk_50000", b.PrepareSave50000, b.EFCore_SaveBulk_50000),
                new("DeleteBatch_10000", b.PrepareDelete10000, b.EFCore_DeleteBatch_10000)
            ]).ConfigureAwait(false);
        }

        /// <summary>按正式基准相同的准备、执行和校验流程验证场景，失败时仍释放实例所属资源。</summary>
        private static async Task ValidateOrmAsync(string name, Func<OrmBenchmark, Task> setup,
            Func<OrmBenchmark, Task<List<TestUser>>> query, Func<OrmBenchmark, SmokeScenario[]> createScenarios)
        {
            var benchmark = new OrmBenchmark();
            try
            {
                await setup(benchmark).ConfigureAwait(false);
                benchmark.ValidateQuery(await query(benchmark).ConfigureAwait(false));
                benchmark.ValidateRows();
                Console.WriteLine($"{name}: GetList passed.");
                foreach (var scenario in createScenarios(benchmark))
                {
                    for (int iteration = 0; iteration < 2; iteration++)
                    {
                        scenario.Prepare();
                        await scenario.Execute().ConfigureAwait(false);
                        benchmark.ValidateRows();
                    }
                    Console.WriteLine($"{name}: {scenario.Name} passed twice.");
                }
            }
            finally
            {
                benchmark.Cleanup();
            }
        }
    }

    /// <summary>描述单个通过性场景，准备动作与实际操作分别执行以复用正式基准的计时边界。</summary>
    internal sealed record SmokeScenario(string Name, Action Prepare, Func<Task> Execute);
}
