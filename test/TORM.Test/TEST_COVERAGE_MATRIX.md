# TORM 当前变更测试矩阵

最新全部 Git 更改复审验证（2026-10-31）：net10.0 使用 `Category!=ExternalDatabase` 执行项目级测试，4001 项通过、0 失败、0 跳过，包含 SQLite、MySQL、PostgreSQL、SQL Server 真实回归；最终定向 156 项全部通过，已包含在完整回归中，不重复累加。本轮新增游标/时间桶参数重名及 SQLite 清空表别名的 18 个实例；修复前 SQLite 边界集合真实复现 3 失败、3 通过。首次四库定向有 15 项因 SQL Server 夹具未预建测试库失败，修正夹具准备后同一套定向全部通过，失败记录保留。net8.0 核心及四个关系型实现库构建均为 0 警告、0 错误。详细修复、14 项性能实测和验证边界维护在 [分表审查与优化报告第 15 节](E:/tgall/src/TORM/TORM分表审查与优化方案.md)。QuestDB、IoTDB、TDengine 的外部服务测试不在本轮执行范围。

| 变更范围 | 直接覆盖测试 |
|---|---|
| `IDbProvider`、MySQL/PostgreSQL/SQL Server 标识符长度 | `IdentifierPolicy_AllProviders_EnforcesCurrentContract` |
| `ISqlBuilder.LikeEscapeClause`、MySQL LIKE 方言 | `QueryContract_AllProviders_ValidatesColumnsAndPaging`、`LikeContract_AllProviders_EscapesLiteralsAndMapsStringComparison` |
| `ExpressionToSqlVisitor` LIKE、转义和 `StringComparison` | `LikeContract_AllProviders_EscapesLiteralsAndMapsStringComparison` |
| `InsertColumnResolver`、Insertable、Savable、四库 BulkCopy、identity、数据库默认值、JSON和时间列 | `InsertColumnPolicy_AllWriteEntrypoints_UseSameColumns`、`BulkCopy_BulkInsertAsync_InsertsEntities`、`BulkCopy_BulkInsert_WithJsonColumns`、`BulkInsertAsync_OnlyIgnoreInsertColumn_ShouldRemainNull` |
| Savable fallback 事务 | `SavableFallback_AllProviders_QueriesAndWritesInsideTransaction` |
| BulkMerge fallback 事务 | `BulkMergeFallback_ExistenceQueryRunsInsideTransaction` |
| Savable 并发插入和更新 | `SavableFallback_ConcurrentUpdates_KeepSingleLastWriterRow`、`SavableFallback_ConcurrentInserts_KeepSingleUniqueRow` |
| Updatable 表达式参数、BatchSize、自定义 Where | `UpdatableExpression_AllProviders_BindsEveryBatchRow` |
| SQLite Updatable 表达式回退 | `Updatable_SetColumnsExpression_BindsCapturedParameterPerRow`、`Updatable_SetColumnsExpression_RewritesCustomWhereParametersPerRow` |
| 时间分表更新/删除与一次性枚举器 | `SplitEntityRouting_AllProviders_ConsumesIteratorOnceAndAvoidsBroadcast` |
| 记录数分表路由 | `RowCountRouting_AllProviders_TargetsExistingPhysicalTable`、`RowCountRouting_EntityWithoutPrimaryKey_ShouldThrow` |
| 混合分表路由 | `HybridRouting_AllProviders_TargetsTimeAndRowCountTable` |
| Queryable 负 Skip/Take、属性名/列名解析 | `QueryContract_AllProviders_ValidatesColumnsAndPaging` |
| 单表 Distinct Count | `DistinctCount_AllProviders_CoversSingleMultiEntityAndWhere` |
| 跨分表 Distinct、Count、投影、分页、HashSet、异步流 | `SplitQuery_AllProviders_UsesGlobalMergeSemantics` |
| ProjectedQueryable 单列标量和复杂投影映射 | `SplitQuery_AllProviders_UsesGlobalMergeSemantics` |
| CodeFirst 新增非空列默认值 | `AddColumnPolicy_AllProviders_AddTypedNonNullableColumnsWithoutStringDefault` |
| 索引表域、schema、列顺序、方向、唯一性 | `IndexPolicy_AllProviders_IsTableScopedAndReportsFullDefinition` |
| CodeFirst 索引差异重建和 DropIndex | `IndexPolicy_CodeFirst_RebuildsMismatchedDefinition` |
| CodeFirst `As` 存在性查询 | `CodeFirst_AsOverride_UsesEffectiveTableNameForExists`、`TableExistsAsync_WithAsOverride_ShouldUseEffectiveTableName` |
| QuestDB rejected/imported/overflow 响应和临时文件清理 | `CsvWriter_RejectedRows_ThrowsAndDeletesTemporaryFile`、`CsvWriter_AcceptedRowsOverflow_ThrowsAndDeletesTemporaryFile`、`CsvWriter_PreCanceled_DoesNotCreateTemporaryFile` |
| QuestDB Multipart Schema 顺序和原始响应 | `ImportCsvStreamAsync_ShouldSendSchemaBeforeDataAndKeepRawResponse`、`ImportCsvStreamAsync_InvalidResponse_ShouldThrowWithRawContent` |
| QuestDB 原生 schema、UTC timestamp、Symbol、CSV 和真实导入 | `Schema_UsesNativeAttributesAndValidatesTimestamp`、`CsvWriter_RealServer_CreatesImportsAndQueries` |
| QuestDB 全 CLR 类型、重复 timestamp/列名、非法 Symbol | `Schema_CurrentClrTypesAndDuplicateContracts_AreExplicit` |
| QuestDB 连接中断 Unknown、本地路径、标识符和临时文件清理 | `CsvWriter_ServerDisconnect_ReportsUnknownAndDeletesTemporaryFile`、`NativeClients_InvalidLocalPathsAndIdentifiers_FailBeforeNetwork` |
| QuestDB 标识符和 SQL 字面量 | `Schema_UsesNativeAttributesAndValidatesTimestamp` |
| Docker 六库端口、账号和连接配置 | `DockerIntegrationSettings_ShouldRemainReproducibleAndAligned` |
| Apache IoTDB 接入方案文档 | `ApacheIoTDbPlan_ShouldContainRequiredDecisionSections` |
| IoTDB 连接串、模型互斥、树/表 schema、Tablet/Record、查询和批次 writer | `ConnectionOptions_RequireExplicitModelAndModelSpecificRoot`、`TreeModel_RealServer_CreatesSchemaWritesTabletAndQueries`、`TableModel_RealServer_CreatesTypedTableWritesTabletAndQueries`、`Client_ModelAccess_IsExplicitAndExclusive` |
| IoTDB 重复/未知连接键、节点 URI 和数值边界 | `ConnectionOptions_InvalidCurrentKeysAndValues_AreRejected` |
| IoTDB 重复 TIME/物理名、缺失列、DATE measurement 和 CLR 类型 | `Metadata_DuplicateAndMissingContracts_ThrowClearly`、`Metadata_CurrentClrTypes_AreMappedExplicitly` |
| TDengine 显式协议、SQL 字面量、非 ADO row reader 和真实 WebSocket | `Options_RequireProtocolAndHideCredentials`、`SqlLiteralRenderer_ReplacesExactTokensOutsideQuotes`、`WebSocket_RealServer_ExecutesAndReadsRows` |
| TDengine database/stable/subtable/KEEP 和 Schemaless 提交结果 | `SchemaClient_RealServer_CreatesStableAndSubtable`、`Schemaless_RealServer_ReturnsCommittedWriteResult` |
| TDengine 非法 options/schema、reader 释放、Schemaless 空批和拒绝 | `Options_InvalidCurrentContract_FailsBeforeOpeningTransport`、`SchemaClient_InvalidDefinitions_AreRejectedBeforeExecution`、`RowReader_NameLookupAndDispose_EnforceResultLifetime`、`Schemaless_EmptyBatch_IsRejectedLocally` |
| 分表批量路由空输入、复合主键、更新/删除、参数上限和查询次数门禁 | `SplitTable_EmptyEntityCollection_DoesNotQueryTables`、`SplitTable_CompositeKeys_RouteOnlyFullTuples`、`SplitTable_RowCountRouting_BatchesExistenceQueriesPerTable`、`SplitTable_RowCountDelete_BatchesExistenceQueriesPerTable`、`SplitTable_RowCountRouting_SplitsLargeKeySetAtParameterLimit` |
| 批量更新参数 token 的字符串、注释、quoted identifier、长短参数名、跨行绑定和分配门禁 | `Updatable_ParameterRewrite_SkipsSqlLiteralsAndComments`、`Updatable_ParameterRewrite_DistinguishesPrefixParameters`、`Updatable_ParameterRewrite_AllocationGate_IsBounded`、`UpdatableExpression_ParameterTokenRewrite_AvoidsPrefixCollisions`、`UpdatableExpression_AllProviders_BindsEveryBatchRow` |
| IgnoreCase 方言映射、通配符等值转义和 SQLite 真实大小写语义 | `Queryable_IgnoreCase_UsesProviderStrategy`、`Sqlite_IgnoreCase_EqualsAndContains_MatchMixedCase`、`LikeContract_AllProviders_EscapesLiteralsAndMapsStringComparison` |
| QuoteName 重复调用分配门禁和 TDengine 尾零文本单次解码 | `QuoteName_RepeatedSimpleNames_StaysWithinAllocationGate`、`TdengineRowReader_TextTrimAndBinaryValue_UseSingleDecodeBoundary` |
| IoTDB 物化上限和精确边界、树/表流式查询、树模型多批次、空批和非法 BatchSize | `IoTdbQueryResult_NonPositiveMaterializationLimit_IsRejectedBeforeRead`、`TableModel_MaterializedQuery_EnforcesRowLimit`、`TableModel_StreamQuery_SupportsEarlyConsumerExit`、`TreeModel_StreamQuery_ReturnsRowsWithoutMaterializingResult`、`TreeWriter_RealServer_WritesMultipleBatchesWithoutDroppingRows`、`TabletWriters_EmptyAndInvalidBatchSizes_AreDeterministic` |
| QuestDB CSV 空输入、批次切分、字段转义、超大字段和临时文件清理 | `CsvWriter_EmptyInputAndInvalidBatchSize_AreHandledLocally`、`CsvWriter_MultipleBatches_StreamsEscapedFieldsAndPreservesCounts`、`CsvWriter_LargeField_StreamsCompleteRowWithoutTemporaryLeak`、`CsvWriter_RejectedRows_ThrowsAndDeletesTemporaryFile` |
| SQL Server、MySQL、PostgreSQL 原生 BulkMerge 对仅更新插入忽略列的覆盖 | `BulkMerge_OnlyIgnoreInsertColumn_UsesNativeMergePath` |
| QuestDB/TDengine 去 ORM/ADO 结构门禁 | `NativeTimeSeriesPackages_ShouldNotContainRelationalProviderShells` |
| 分表目录严格身份、近似表隔离、数据库键比较 | `Routing_RejectsWildcardNeighbors_AndPreservesDatabaseKeyEquality`、`SplitGlobalQueries_ExecuteOnEveryProvider` |
| 分表原生 Bulk、同月份新键合并、跨表原子写入 | `BulkAndIdentity_UsePhysicalTables`、`SplitNativeBulk_RespectsRoutingAndAtomicDataWrites`、`FailedBatch_ReleasesEveryReservation_AndRollsBackEarlierTables` |
| 全局聚合、Distinct、加权平均、聚合前分页及未投影排序列 | `Aggregate_UsesGlobalRows_DistinctAndExplicitPaging`、`SplitGlobalQueries_ExecuteOnEveryProvider` |
| 物理表独立唯一索引、稳定命名、清空保留触发器和约束 | `UniqueIndexes_AreIndependent_AndSurviveTruncate`、`IndexPolicy_CodeFirst_RebuildsMismatchedDefinition` |
| 空目录、超过 10000 周期、最大日期、混合倒置范围、501 表及无排序深分页 | `EmptyDirectories_DoNotProbeLogicalOrInventedTables`、`TimeRanges_IncludeLateTables_AndMaximumDate`、`ManyTables_RespectProviderUnionBudget` |
| 同库副本/根客户端共享容量、真实并发、整批租约及准备失败 | `Capacity_IsSharedAcrossConnections`、`PreparationFailure_ReleasesWholeBatchBeforeStartingTransaction`、`FailedBatch_ReleasesEveryReservation_AndRollsBackEarlierTables` |
| 分表取消、外部事务回滚/释放、未知提交与回调异常隔离 | `Cancellation_ReleasesReservationsAndRollsBackData`、`ExternalRollback_RestoresCapacityAndInitialization`、`CanceledCommit_ReportsUnknownAndRetainsCapacityConservatively`、`SplitCapacity_FollowsExternalTransactionOutcome` |
| 分表维护、禁用时间策略、SQL 预算、目录刷新与 WAL 保留 | `MaintenanceAndDisabledTime_UseEffectivePhysicalStrategy`、`HotPaths_StayWithinSqlBudgets_AndRefreshExternalDdl`、`DbMaintenance_SqliteConnectionStringOptions_AppliesJournalModeAndSynchronous` |
| MySQL 原生加载警告失败、缺表/缺索引不隐式提交外部事务 | `SplitNativeBulk_RespectsRoutingAndAtomicDataWrites`、`SplitCapacity_FollowsExternalTransactionOutcome` |
| SQL Server 空二进制参数、四库投影失败后连接可继续使用 | `Parameters_ShouldPreserveBinaryAcrossInsertUpdateAndQuery`、`SplitGlobalQueries_ExecuteOnEveryProvider` |
| 物理 SQL 异步预览、安全时间裁剪、捕获变量及布尔包装不漏表 | `PreviewAndPruning_UsePhysicalTablesAndSafeDateBounds`、`CompletionContracts_ExecuteOnEveryProvider` |
| 无总数游标、跨表重复键、完整复合键、空二进制键及非法令牌 | `CursorPaging_UsesPhysicalTableAndCompleteKeyWithoutCount`、`CursorPaging_RoundTripsEmptyAndBinaryKeys`、`CompletionContracts_ExecuteOnEveryProvider` |
| 四库游标内部参数与调用方带前缀/无前缀同名参数避让，逐页完整性 | `CursorPaging_PreservesCallerParameterNames`（8 个实例） |
| 四库时间桶内部宽度参数与调用方带前缀/无前缀同名参数避让，过滤及聚合结果 | `TimeBuckets_PreserveCallerParameterNames`（8 个实例） |
| SQLite 同名/大写表名别名清空行、复位自增序列 | `SqliteTruncate_ResetsRowsAndIdentityThroughTableAlias`（2 个实例） |
| Savable 分表、全已有键的原子回滚、显式搬移及拒绝隐式修改分表列 | `ExistingOnlyMergeAndSavable_RollBackEveryPhysicalTable`、`ExplicitMove_IsAtomicAndPreservesIdentity`、`CompletionContracts_ExecuteOnEveryProvider` |
| 自定义公开租约的错误分配、在途容量归属及首匹配桶顺序 | `PublicReservations_RejectInvalidAllocationAndRetainInFlightCapacity`、`DuplicateKeys_KeepFirstEntityRoutingTarget` |
| 协调写入的外部事务重入、取消等待、服务器物理会话淘汰 | `CoordinatedWrites_CancelWaiterWithoutReleasingOwner`、`ServerCoordination_DiscardsPhysicalSessionAndKeepsOwner`、`CompletionContracts_ExecuteOnEveryProvider` |
| PostgreSQL/SQL Server 非默认 schema、PostgreSQL 大小写缓存邻表、SQL Server 引号及最大长度表名 | `CompletionContracts_ExecuteOnEveryProvider` |
| 显式结构同步保留同表及其它表的活动预留 | `ExplicitSchemaSync_PreservesOutstandingReservations` |
| 无排序实体浅页不统计历史表、跨空表及筛选未命中继续读取 | `ShallowReads_DoNotCountHistoricalTables` |
| 可空条件分类、空整数参数类型、四库普通更新/Savable/BulkUpdate/BulkMerge | `NullableRoutingKeys_RecognizeExistingRows`、`NullableKeys_ModifyThroughEverySplitEntry` |
| 大批次容量索引、旧桶回收、部分配额、重复收尾 | `Reservations_ReuseReleasedBucketsAndPartialCapacity` |
| SQLite 大小写别名共享额度、PostgreSQL 大小写邻表维护隔离 | `SqliteTableCase_SharesOutstandingCapacity`、`Maintenance_PreservesOtherLogicalTableReservations` |
| 自定义数字命名策略通过能力契约解析混合目录 | `CustomNumericStrategy_UsesHybridCatalogContract` |
| 四库空目录数值聚合、日期列投影及实际执行异步 SQL 预览 | `EmptyCatalog_ExecutesTypedAggregatesAndProjections` |
| 四库误传邻表不删除目标索引、SQLite 大小写名称与同名临时索引隔离 | `DropIndex_PreservesIndexesOwnedByAnotherTable`、`SqliteDropIndex_DoesNotDeleteShadowingTemporaryIndex` |
| SQLite 三种标准连接串别名在双客户端预热后共享容量，并保留 WAL | `SqliteConnectionAliases_ShareCapacityAndPreserveWal`（3 个实例） |
| 四库自定义目录条件更新、删除，PostgreSQL 大小写邻表保持独立 | `ConditionalMutations_RespectCustomCatalogNames`（8 个实例） |

## Gateway 时序层补充覆盖

| 层级 | 直接覆盖测试 |
|---|---|
| 原生模板所有 GroupMode、时间窗口、默认值和参数 scanner | `NativeHistoryTemplateTests` |
| 关系型 capability 与时序类型隔离 | `TimeSeriesWriterCapabilityTests` |
| QuestDB 默认、自定义显式模板、自动 DDL/INSERT、条件安全、QueryOnly | `QuestDbHistoryWriterTests` |
| TDengine 默认、自定义自动/显式模板、分组子表、序列聚合、QueryOnly | `TdengineHistoryWriterTests` |
| IoTDB 表模型、树/表路由、自定义 SQL 和引号内参数保护 | `IoTdbHistoryWriterTests` |

矩阵中的 `AllProviders` 用例使用 `AllAvailableDbTypes`，在 SQLite、MySQL、PostgreSQL、SQL Server 上执行；QuestDB 使用独立真实 REST/CSV 集成测试。

## 生产文件覆盖清单

- `src/TORM/Ado/DbProvider/IDbProvider.cs`：标识符契约测试。
- `src/TORM/Sql/ISqlBuilder.cs`、`src/TORM/Sql/SqlBuilderBase.cs`、`src/TORM.MySql/Sql/MySqlSqlBuilder.cs`：LIKE方言测试。
- `src/TORM/Sql/ExpressionToSqlVisitor.cs`：LIKE和StringComparison测试。
- `src/TORM/Insertable/InsertColumnResolver.cs`、`src/TORM/Insertable/InsertableProvider.cs`、`src/TORM/Savable/SavableProvider.cs`：统一插入列和事务测试。
- `src/TORM/BulkCopy/BulkCopyProvider.cs`、`src/TORM.MySql/BulkCopy/MySqlBulkCopyProvider.cs`、`src/TORM.PostgreSql/BulkCopy/PostgreSqlBulkCopyProvider.cs`、`src/TORM.SqlServer/BulkCopy/SqlServerBulkCopyProvider.cs`：BulkInsert和BulkMerge测试。
- `src/TORM.QuestDb/QuestDb/Driver/QuestDbClient.cs`、`src/TORM.QuestDb/Schema/QuestDbSchema.cs`、`src/TORM.QuestDb/Schema/QuestDbTableClient.cs`、`src/TORM.QuestDb/Write/QuestDbCsvBulkWriter.cs`：QuestDB真实导入、schema、拒绝响应和临时文件生命周期测试。
- `src/TORM/Updatable/UpdatableProvider.cs`、`src/TORM.Sqlite/Updatable/SqliteUpdatableProvider.cs`：批量表达式参数测试。
- `src/TORM/Deletable/DeletableProvider.cs`、`src/TORM/SplitTable/SplitTableEntityRouter.cs`：时间、记录数和混合分表路由测试。
- `src/TORM/Queryable/OrmQueryableProvider.cs`、`src/TORM/Queryable/OrmQueryableProvider.ProjectedQueryable.cs`：Distinct、Count、投影和全局分页测试。
- `src/TORM/CodeFirst/CodeFirstBase.cs`、`src/TORM/DbMaintenance/IDbMaintenance.cs`、`src/TORM/DbMaintenance/DbMaintenanceBase.cs`：表名覆盖和索引契约测试。
- `src/TORM.MySql/DbMaintenance/MySqlDbMaintenance.cs`、`src/TORM.PostgreSql/DbMaintenance/PostgreSqlDbMaintenance.cs`、`src/TORM.SqlServer/DbMaintenance/SqlServerDbMaintenance.cs`、`src/TORM.Sqlite/DbMaintenance/SqliteDbMaintenance.cs`：四库新增列、索引读取和重建测试。
- `src/TORM.MySql/Ado/DbProvider/MySqlProvider.cs`、`src/TORM.PostgreSql/Ado/DbProvider/PostgreSqlProvider.cs`、`src/TORM.SqlServer/Ado/DbProvider/SqlServerProvider.cs`：数据库标识符长度测试。
- `src/TORM/SplitTable/SplitTableRuntime.cs`、`RowCountTableState.cs`、`RowCountTableReservation.cs`、`SplitTableWriteExecutor.cs`、`SplitTableSqlBuilder.cs`：分表容量、事务、SQL预算、目录失效及大量表全局查询测试。
- `src/TORM.Sqlite/Ado/DbProvider/SqliteProvider.cs`、`src/TORM.Sqlite/CodeFirst/SqliteCodeFirst.cs`、`src/TORM.MySql/CodeFirst/MySqlCodeFirst.cs`：实现库承担存储身份、连接级初始化及DDL事务规则；真实文件WAL、隔离容量和MySQL事务测试。
- `src/TORM.MySql/BulkCopy/MySqlBulkLoadException.cs`、`src/TORM.SqlServer/Savable/SqlServerSavableProvider.cs`：原生加载警告进入回滚和按列参数类型绑定。
- `src/TORM.IoTDB/Attributes/IoTdbColumnAttribute.cs`、`src/TORM.IoTDB/Attributes/IoTdbDeviceAttribute.cs`、`src/TORM.IoTDB/Attributes/IoTdbMeasurementAttribute.cs`、`src/TORM.IoTDB/Attributes/IoTdbTableAttribute.cs`、`src/TORM.IoTDB/Attributes/IoTdbTimestampAttribute.cs`：双模型映射和错误模型测试。
- `src/TORM.IoTDB/IoTdbClient.cs`、`src/TORM.IoTDB/IoTdbModel.cs`、`src/TORM.IoTDB/IoTdbConnectionOptions.cs`、`src/TORM.IoTDB/IoTdbConnectionStringBuilder.cs`、`src/TORM.IoTDB/IoTdbIdentifier.cs`：连接串、模型互斥、标识符和安全诊断测试。
- `src/TORM.IoTDB/IoTdbDataType.cs`、`src/TORM.IoTDB/IoTdbColumnCategory.cs`、`src/TORM.IoTDB/IoTdbValueConverter.cs`、`src/TORM.IoTDB/IoTdbSqlLiteralEncoder.cs`：类型映射、TAG约束、UTC毫秒和字面量测试。
- `src/TORM.IoTDB/IoTdbTreeSchema.cs`、`src/TORM.IoTDB/IoTdbTreeClient.cs`、`src/TORM.IoTDB/IoTdbTreeCodeFirst.cs`、`src/TORM.IoTDB/IoTdbTreeTabletWriter.cs`：树模型真实schema、Record、Tablet、分批和查询测试。
- `src/TORM.IoTDB/IoTdbTableSchema.cs`、`src/TORM.IoTDB/IoTdbTableClient.cs`、`src/TORM.IoTDB/IoTdbTableCodeFirst.cs`、`src/TORM.IoTDB/IoTdbTableTabletWriter.cs`：表模型真实数据库、TIME/TAG/FIELD、Tablet、分批和分页测试。
- `src/TORM.IoTDB/IoTdbQueryClient.cs`、`src/TORM.IoTDB/IoTdbQueryResult.cs`、`src/TORM.IoTDB/IoTdbOperationException.cs`：真实SessionDataSet物化、时间列映射和错误边界测试。
- `src/TORM.TaosData/TdengineConnectionOptions.cs`、`src/TORM.TaosData/TdengineProtocol.cs`、`src/TORM.TaosData/TdengineClient.cs`、`src/TORM.TaosData/TdengineRowReader.cs`、`src/TORM.TaosData/TdengineSqlLiteralEncoder.cs`、`src/TORM.TaosData/TdengineSchemaClient.cs`、`src/TORM.TaosData/TdengineWriteResult.cs`：显式协议、脱敏配置、原生执行、列名读取、schema、Schemaless 提交状态、资源释放和字面量测试。
