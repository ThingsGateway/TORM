# ORM 性能基准

对比 TORM、SqlSugar、FreeSql 和 EF Core，目标框架为 .NET 10。本目录的 BenchmarkDotNet 基准覆盖 SQLite；以下最终短测另覆盖 SQL Server、PostgreSQL、MySQL。

## 最终结果（2026-11-22）

当前实现 **1123 项定向回归通过**。四库直接对照的 20 个组合中，TORM 有 **16 个耗时中位数更低、19 个客户端 CPU 周期更少、19 个累计托管分配更少**。SQL Server 条件删除，以及 MySQL 批量插入、查询和条件删除的耗时仍落后；MySQL 查询的周期与分配也略高，目标尚未全部达到。Count、投影、流式和分表查询另完成[四库补充入口验证](results/2026-11-22-query-omissions.md)，与下表的普通 CRUD 负载分别记录。

环境为 Windows 10、Ryzen 9 5900X、Release / .NET 10.0.15，固定 `DOTNET_TieredCompilation=0`。SQLite 使用 WAL + FULL；服务器为 Docker 中的 SQL Server 2022、PostgreSQL 17 和 MySQL 8.4。

### 四库 CRUD：TORM 与 EF Core + BulkExtensions

每格顺序为 **TORM / EF Core + BulkExtensions**，GC 使用分号分隔两者。EF Core 为 10.0.15，BulkExtensions 为对应 10.0.2 上游源码构建；EF 批量写入使用 BulkExtensions，查询使用无跟踪编译查询，删除使用 `ExecuteDeleteAsync`。选列更新只修改 Age，查询预置 50,000 条并返回 25,000 条，其他场景均操作 10,000 条。

| 数据库 | 场景 | 耗时 ms | CPU ms | 百万 CPU 周期 | 托管分配 KiB | GC 合计 |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| SQLite | 批量插入 10,000 条 | 26.67 / 35.31 | 28.65 / 36.46 | 100.70 / 125.99 | 2819.87 / 14504.62 | 0/0/0；0/0/0 |
| SQLite | 全列批量更新 10,000 条 | 32.75 / 43.19 | 33.85 / 41.67 | 118.89 / 161.16 | 2820.64 / 14506.66 | 0/0/0；0/0/0 |
| SQLite | 选列批量更新 10,000 条 | 18.16 / 26.41 | 13.02 / 23.44 | 60.47 / 91.49 | 1492.14 / 4491.22 | 0/0/0；0/0/0 |
| SQLite | 查询 25,000 条 | 43.62 / 52.50 | 44.70 / 53.82 | 167.99 / 196.27 | 3446.26 / 5006.62 | 6/0/0；6/0/0 |
| SQLite | 条件删除 10,000 条 | 5.05 / 6.58 | 5.21 / 5.21 | 12.01 / 18.03 | 4.40 / 7.59 | 0/0/0；0/0/0 |
| SQL Server | 批量插入 10,000 条 | 126.59 / 146.09 | 18.23 / 31.25 | 69.80 / 131.19 | 2132.03 / 9818.04 | 0/0/0；0/0/0 |
| SQL Server | 全列批量更新 10,000 条 | 157.55 / 340.41 | 18.23 / 31.25 | 71.13 / 128.46 | 2066.47 / 9854.93 | 0/0/0；0/0/0 |
| SQL Server | 选列批量更新 10,000 条 | 71.17 / 179.61 | 2.60 / 20.83 | 24.30 / 71.70 | 497.19 / 5852.71 | 0/0/0；0/0/0 |
| SQL Server | 查询 25,000 条 | 23.59 / 26.22 | 26.48 / 26.48 | 103.69 / 106.76 | 5496.20 / 5525.85 | 6/0/0；6/0/0 |
| SQL Server | 条件删除 10,000 条 | 15.90 / 13.83 | 2.60 / 0.00 | 1.71 / 1.95 | 6.52 / 9.19 | 0/0/0；0/0/0 |
| PostgreSQL | 批量插入 10,000 条 | 71.01 / 82.03 | 20.83 / 33.85 | 89.99 / 121.91 | 1568.78 / 4616.45 | 0/0/0；0/0/0 |
| PostgreSQL | 全列批量更新 10,000 条 | 113.78 / 121.64 | 26.04 / 31.25 | 95.54 / 118.30 | 1575.93 / 4647.15 | 0/0/0；0/0/0 |
| PostgreSQL | 选列批量更新 10,000 条 | 92.30 / 98.45 | 2.60 / 10.42 | 25.54 / 30.05 | 479.20 / 1180.27 | 0/0/0；0/0/0 |
| PostgreSQL | 查询 25,000 条 | 22.78 / 23.21 | 17.80 / 19.97 | 69.47 / 70.44 | 3461.31 / 3473.95 | 6/0/0；6/0/0 |
| PostgreSQL | 条件删除 10,000 条 | 7.86 / 8.55 | 0.00 / 0.00 | 1.34 / 1.81 | 5.32 / 8.95 | 0/0/0；0/0/0 |
| MySQL | 批量插入 10,000 条 | 100.70 / 95.12 | 15.62 / 28.65 | 60.44 / 104.50 | 3205.24 / 11160.00 | 0/0/0；0/0/0 |
| MySQL | 全列批量更新 10,000 条 | 146.27 / 450.54 | 15.62 / 44.27 | 65.54 / 122.69 | 3216.87 / 11197.05 | 0/0/0；0/0/0 |
| MySQL | 选列批量更新 10,000 条 | 135.23 / 327.93 | 2.60 / 18.23 | 16.30 / 73.85 | 495.59 / 7494.01 | 0/0/0；0/0/0 |
| MySQL | 查询 25,000 条 | 35.65 / 33.57 | 23.00 / 19.53 | 83.47 / 77.89 | 3462.54 / 3460.14 | 6/0/0；6/0/0 |
| MySQL | 条件删除 10,000 条 | 35.19 / 31.68 | 0.00 / 0.00 | 1.67 / 2.10 | 6.98 / 11.66 | 0/0/0；0/0/0 |

每个组合六样本，来自两个独立进程，每进程两次预热、三次记录，轮内交替 ORM 顺序。查询每个测量窗口执行六次，其他场景执行一次；耗时与累计分配按单次操作归一化后取中位数，CPU ms 与周期取平均值，GC 是六个窗口的 Gen0/1/2 合计。准备、主动 GC 和逐字段结果验证均在计时外。CPU 时间为零不代表零成本；分配是累计托管字节，不代表工作集、峰值或 GC 后存活堆。

普通 MySQL 实体更新的 CPU 表现仍待确认。该项属于普通 `UpdatableRange`，与表中的原生 `BulkUpdate` 分开判断。

### SQLite 四 ORM：最终实现

下表使用独立的 QuickCrud 宿主，各组合六样本；耗时和分配为中位数，CPU 为平均值，GC 为六个测量窗口合计。EF 使用 BulkExtensions 发布包 10.0.1，不与上面的源码 10.0.2 四库组混用。该宿主没有采集 CPU 周期。

| 场景 | ORM | 耗时 ms | 耗时范围 ms | CPU ms | 托管分配 KiB | GC 合计 |
| --- | --- | ---: | --- | ---: | ---: | --- |
| 查询 25,000 条 | TORM | 36.31 | 33.15–41.76 | 37.33 | 3275.25 | 6/0/0 |
| 查询 25,000 条 | SqlSugar | 115.38 | 103.82–128.89 | 115.02 | 11307.71 | 24/6/0 |
| 查询 25,000 条 | FreeSql | 57.15 | 52.22–65.92 | 58.16 | 7189.05 | 12/6/0 |
| 查询 25,000 条 | EFCore+BulkExtensions | 43.15 | 40.72–49.82 | 45.14 | 4519.15 | 6/0/0 |
| 批量插入 10,000 条 | TORM | 27.13 | 24.43–39.59 | 31.25 | 3211.49 | 0/0/0 |
| 批量插入 10,000 条 | SqlSugar | 89.35 | 76.23–100.68 | 83.33 | 33513.20 | 6/0/0 |
| 批量插入 10,000 条 | FreeSql | 91.69 | 79.45–105.23 | 85.94 | 31344.51 | 6/0/0 |
| 批量插入 10,000 条 | EFCore+BulkExtensions | 39.03 | 32.66–48.77 | 44.27 | 14663.21 | 0/0/0 |
| 批量更新 50,000 条 | TORM | 162.22 | 150.93–183.64 | 153.65 | 16024.30 | 0/0/0 |
| 批量更新 50,000 条 | SqlSugar | 474.11 | 431.28–488.83 | 453.12 | 165001.35 | 54/12/0 |
| 批量更新 50,000 条 | FreeSql | 895.51 | 822.47–1021.87 | 906.25 | 343079.88 | 120/8/6 |
| 批量更新 50,000 条 | EFCore+BulkExtensions | 215.18 | 201.53–230.44 | 216.15 | 73102.20 | 24/0/0 |
| 条件删除 10,000 条 | TORM | 5.90 | 4.93–22.13 | 0.00 | 3.97 | 0/0/0 |
| 条件删除 10,000 条 | SqlSugar | 5.64 | 3.11–13.65 | 0.00 | 16.50 | 0/0/0 |
| 条件删除 10,000 条 | FreeSql | 6.64 | 4.98–10.79 | 2.60 | 9.41 | 0/0/0 |
| 条件删除 10,000 条 | EFCore+BulkExtensions | 6.01 | 4.56–13.22 | 5.21 | 8.56 | 0/0/0 |

完整测量口径、耗时范围、对应上游源码及原始样本见[最终实测报告](results/2026-11-22-crud-short-validation.md)。原始汇总分别为[四库 CRUD](results/2026-11-22-round4/delivery-cross-summary.json)与[SQLite 四 ORM](results/2026-11-22-round4/delivery-orm-summary.json)。短测只描述上述固定负载，不能据范围重叠的样本断言稳定排名。

## 使用的接口

| 场景 | TORM | SqlSugar | FreeSql | EF Core |
| --- | --- | --- | --- | --- |
| 普通插入 | `InsertableRange` | `Insertable` | `Insert().NoneParameter()` | `AddRange` + `SaveChangesAsync(false)` |
| 批量插入 | `BulkCopy().BulkInsertAsync` | `Fastest().BulkCopyAsync` | `Insert().NoneParameter()` | BulkExtensions `BulkInsertAsync` |
| 实体更新 | `UpdatableRange` | `Updateable` | `SetSource().NoneParameter()` | `UpdateRange` + `SaveChangesAsync(false)` |
| 批量更新 | `BulkCopy().BulkUpdateAsync` | `Fastest().BulkUpdateAsync` | `SetSource().NoneParameter()` | BulkExtensions `BulkUpdateAsync` |
| 保存 | 原生 upsert | `Storageable` | `InsertOrUpdate` | BulkExtensions `BulkInsertOrUpdateAsync` |
| 批量保存 | `BulkCopy().BulkMergeAsync` | `Fastest().BulkMergeAsync` | `InsertOrUpdate` | BulkExtensions `BulkInsertOrUpdateAsync` |
| 查询 | 实体列表 | 实体列表 | 实体列表 | 无跟踪编译查询 |
| 条件删除 | 条件 SQL | 条件 SQL | 条件 SQL | 原生 `ExecuteDeleteAsync` |

EF Core 原生批处理关闭自动变更检测，保存时跳过接受状态，随后清空跟踪器。上下文、客户端及连接均在同一用例内复用。EF Core 没有原生的实体集合 upsert 或批量复制接口，扩展用例在报告中明确显示为 `EFCore+BulkExtensions`。普通批处理与批量接口分别比较，不能把扩展结果当成原生 `SaveChanges` 的性能。

FreeSql 的 SQLite 提供程序使用无参数范围写入；`InsertOrUpdate` 的 SQLite 实现本身使用无参数 SQL。TORM 使用 SQLite 提供程序的事务和预备语句路径。各库按提供程序自身的语句限制拆批，基准不逐实体调用批量接口。

## 数据与计时

- 四个 ORM 使用相同的 SQLite 表结构、主键、字段类型和确定性输入。
- 各自使用独立数据库，统一设置 `journal_mode=WAL`、`synchronous=FULL`，不关闭提交持久性。
- 普通插入和批量插入分别测试一万、五万条。
- 查询预置五万条，返回两万五千条有效记录。
- 普通更新预置一千条，批量更新预置五万条；输入保持主键相同并修改全部非主键字段。
- 保存分别测试一千、五万条，每次一半更新、一半新增。
- 删除每次预置一万条，计时只包含条件删除。
- `IterationSetup` 在计时外恢复数据，`IterationCleanup` 逐行校验主键和全部字段。写入每轮只调用一次，避免后续调用变成重复插入或空操作。
- 输入覆盖字符串引号、字符串空值、可空整数、布尔值、日期和整数枚举。
- `UpdateSqlRewrite_1000` 仅测试 TORM 的 SQL 构造，不参与数据库执行场景的横向比较。

FreeSql.Provider.Sqlite 使用 System.Data.SQLite，其它三个 ORM 使用 Microsoft.Data.Sqlite。结果包含对应驱动的成本与 SQLite 引擎差异，不能仅归因于 ORM 本身。第三方 NuGet 包的优化标记由包发布方决定，项目保留禁用该验证器的设置；运行自身代码仍须使用 Release。

## 运行

在工作区根目录执行：

```powershell
dotnet run --project TORM/benchmark/TORM.Benchmark -c Release -f net10.0 -- --smoke
dotnet run --project TORM/benchmark/TORM.Benchmark -c Release -f net10.0 -- --filter '*'
```

`--smoke` 验证四个 ORM 的查询，并连续验证每个写入场景两轮，异常将返回失败退出状态。不带参数仍可使用交互菜单。

数据库和 BenchmarkDotNet 报告位于工作区的 `.codex-temp`；常规 `dotnet run` 的构建文件仍使用项目的 `bin` / `obj`，需要隔离时显式传入 `UseArtifactsOutput` 与 `ArtifactsPath`。每个实例在全局清理时释放连接并删除自有数据库；报告保留。正式性能对比使用独立进程、默认预热与统计配置，并保持相同机器负载；少量迭代用于执行验证和热点对照，不据此给出稳定排名。
