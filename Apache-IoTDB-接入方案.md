# TORM/ThingsGateway 三种时序数据库原生客户端接入与重构方案

> 评估日期：2026-08-30
> 评估基线：Apache IoTDB 2.0.x（实现基线建议固定为 2.0.8）、TDengine（Taos）、QuestDB、TORM 和 ThingsGateway 当前 `master`

## 结论

技术上可接入，但不建议把 IoTDB 当成传统关系型数据库，直接承诺 TORM 的完整 CRUD、事务和 Upsert 语义。

推荐分两层实施：

1. **ThingsGateway 设备/变量场景**：使用 IoTDB **树模型**，设备映射为 device path，变量映射为 measurement，使用 `SessionPool + Tablet/Record` 写入，查询使用路径和原生 SQL。
2. **行式历史/宽表场景**：使用 IoTDB **表模型**，使用 `TableSessionPool + Tablet` 和表模型 SQL；适合明确需要“行 + 列 + TAG/ATTRIBUTE/FIELD”的数据。
3. **三种时序后端的自定义 SQL 模式**：IoTDB 表模型、TDengine（Taos）和 QuestDB 都支持 Gateway 的自定义建表、插入、保留/清理、分组和分页查询配置，但必须由各自专用 writer 执行，清理语法按数据库能力分别校验。
4. **TORM 公共包场景**：在同一个 `TORM.IoTDB` 包中提供树/表两套显式实现，由 `Model=tree|table` 配置选择；两套模型使用独立的元数据解析和写入器，不自动探测、不失败回退。

两种模型都是当前版本的一等能力，但一个实体映射只能绑定一种模型。旧版服务端兼容不作为隐式回退路径。

Gateway 历史存储的模型分工建议如下：

| 后端 | 默认模式 | `CustomSqlEnable=true` 模式 | 物理组织 |
|---|---|---|---|
| IoTDB | 树模型：设备路径 + measurement | 表模型自定义 SQL 宽表 | 树模型按设备路径；表模型单表 |
| TDengine（Taos） | 超级表 + 每变量一个子表（保持现有默认行为） | 超级表 + 每个分组一个子表 | 自定义模式的子表按分组稳定命名 |
| QuestDB | 固定历史表 + 当前 TORM REST/CSV BulkCopy | 自定义 SQL 宽表 | 单表，分区/TTL 由 QuestDB 管理 |

## 合并后的统一实施总纲

本文件是三种时序数据库接入与重构的唯一实施依据，不再把 IoTDB 接入和 QuestDB/TDengine 去 ADO.NET 当作两个互不关联的项目。三者共享 Gateway 历史业务入口，但在 TORM 包内保持独立的原生客户端、元数据、写入协议、查询结果和资源生命周期。

### 合并边界

合并后的工作范围同时包含：

1. `TORM.IoTDB` 的树模型、表模型、连接配置、schema、Tablet/Record 写入和原生查询；
2. `TORM.QuestDb` 从有限关系型 Provider 外壳迁移到 REST SQL、临时 CSV `/imp`、独立 schema 和结果模型；
3. `TORM.TaosData` 从 `OrmClient/IAdo/DbDataReader` 外壳迁移到 Native/WebSocket、STMT/Schemaless、block reader 和 TMQ；
4. ThingsGateway 三种时序 writer 的创建、初始化、写入、查询、清理、连接测试和释放；
5. Gateway writer 基类与关系型 capability 的重新划界；
6. TORM 核心对 QuestDB 专有枚举、属性和元数据字段的清理；
7. 单元测试、真实 Docker 集成测试、Gateway 回归、性能基线和发布门禁。

不在范围内的内容：不新增三库通用 ORM，不为时序库补伪事务或伪参数化，不引入 QuestDB ILP，不自动切换 TDengine Native/WebSocket，不把 IoTDB 包装成完整 `IDbProvider`。

### 用户层行为冻结约束

QuestDB 和 TaosData 的用户层逻辑不得因为底层客户端重构而随意变化。以下行为是迁移前后必须保持的当前版本契约：

| 契约面 | QuestDB | TDengine（TaosData） |
|---|---|---|
| Gateway 数据库类型 | 保留 `HisDataDatabaseType.QuestDb` 及现有 writer 路由 | 保留 `HisDataDatabaseType.TDengine` 及现有 writer 路由 |
| 配置入口 | 保留连接串、批次、超时、自定义 SQL、查询和清理配置的用户含义 | 保留连接串、协议选择、批次、自定义 SQL、分组、查询和清理配置的用户含义 |
| 默认物理模型 | 继续写入现有字符串/数值历史表 | 继续使用超级表和现有子表命名、分组规则 |
| 默认写入 | 继续采用单批单临时 CSV 文件并调用 `/imp` | 继续采用当前 stable/subtable 批量写入语义，由原生 STMT/Schemaless 实现承载 |
| 自定义 SQL | 保留占位符、分组、建表、插入、清理和查询功能 | 保留占位符、分组、建表、插入、清理和查询功能 |
| 查询结果 | 分页总数、行内容、时间范围、变量过滤和序列结果保持一致 | 分页总数、行内容、时间范围、变量过滤和序列结果保持一致 |
| 可靠写入 | 只有服务端确认提交后才确认 CacheDB 出站记录 | 只有服务端确认提交后才确认 CacheDB 出站记录 |
| QueryOnly | 不建表、不写入，只执行允许的查询路径 | 不建表、不写入，只执行允许的查询路径 |
| 异常和取消 | 失败必须可见，拒绝行不能当成功；取消后释放响应和临时文件 | 失败必须可见；取消能力按所选协议真实暴露并释放 result/connection lease |

底层允许变化的只有：客户端持有方式、协议调用、row reader、schema 描述、参数渲染、资源释放和诊断对象。任何表名、列名、分组键、分页规则、时间单位、配置字段或业务返回 DTO 的变化，都必须有单独需求和显式回归测试，不能夹带在本次原生客户端重构中。

### 统一目标架构

```text
ThingsGateway 用户配置、历史业务接口和返回 DTO
│
├─ SqlHisDataForwardWriter
│  └─ TORM OrmClient（SQL Server / MySQL / PostgreSQL / SQLite）
│
├─ QuestDbHisDataForwardWriter
│  ├─ QuestDbClient（REST /exec、/imp）
│  ├─ QuestDbTableClient（建表、列检查、TTL）
│  └─ QuestDbCsvBulkWriter<T>（单批单临时文件）
│
├─ TDengineHisDataForwardWriter
│  ├─ TdengineClient（显式 Native 或 WebSocket）
│  ├─ TdengineSchemaClient（database、stable、subtable）
│  ├─ TdengineWriteClient（STMT / Schemaless）
│  └─ TdengineRowReader（原始 block 生命周期）
│
└─ IoTdbHisDataForwardWriter
   ├─ IoTdbTreeClient（SessionPool、Record/Tablet）
   └─ IoTdbTableClient（TableSessionPool、Tablet、SQL）
```

Gateway 只统一历史业务能力，不统一三种数据库的传输和结果对象。`QuestDbWriteResult`、`TdengineWriteResult` 和 IoTDB 操作结果可以表达同样的提交状态，但不通过一个跨数据库基类强行共享生命周期。

### 迁移依赖和执行顺序

```text
P0 冻结用户层行为和 Docker 基线
 │
 ├── P1A IoTDB 双模型客户端 ───────────────┐
 ├── P1B QuestDB 独立客户端 ──────────────┤
 └── P2  TDengine 独立客户端 ─────────────┤
                                           ▼
                              P3 Gateway writer 契约清理
                                           │
                                           ▼
                              P4 核心耦合删除和发布验收
```

执行约束：

1. 每个 writer 先建立迁移前行为测试，再替换底层；
2. 新客户端在真实数据库通过 schema、写入和查询闭环后，才切换 Gateway 生产路径；
3. Gateway 切换完成且不存在旧调用点后，才删除 Provider/ADO 类型；
4. 核心枚举和元数据字段最后删除，避免中间状态让其他关系型 Provider 无法构建；
5. 每个阶段都必须保持四种关系型数据库的 TORM 测试通过；
6. 不保留生产双路径、旧 API 转发壳或失败回退。

### 文件级交付清单

| 阶段 | 新建或保留 | 替换或删除 | 完成证据 |
|---|---|---|---|
| IoTDB | `TORM.IoTDB` 的 options、tree/table client、schema、writer、query result | 不新增 `IoTDBProvider/IoTDBAdo` | Tree/Table 真实 Docker 建表、1/100/10000 行写入和查询 |
| QuestDB | 现有 `QuestDbClient`、独立 attributes/schema、`QuestDbCsvBulkWriter<T>` | `QuestDbProvider`、`QuestDbDbBind`、旧 CodeFirst/BulkCopy、核心 QuestDB 元数据 | `/exec`、`/imp`、部分拒绝、临时文件清理和 Gateway 查询闭环 |
| TDengine | transport、`TdengineClient`、schema、write result、row reader、TMQ | `TaosDataOrmClient`、`TaosDataAdo`、ADO Core | Native/WS DDL、stable/subtable、写入、block query、Gateway 回归 |
| Gateway | 三个专用 writer、时序模板 renderer、关系型 capability | 基类 `GetOrmClient()` 强制契约、时序 writer 的抛异常占位实现 | 默认/自定义 SQL、QueryOnly、分页、序列、清理、可靠确认 |
| TORM 核心 | 四种关系型数据库现有契约 | `DatabaseType.QuestDb`、QuestDB 专有属性和 EntityInfo 字段 | 全仓搜索无残留，关系型完整套件通过 |

### 测试追踪和发布判定

每项变更必须能从“需求 -> 测试方法 -> 真实服务 -> 结果”追踪，不能只以 mock 或编译成功结案：

| 需求 | 单元/契约测试 | 真实 Docker | Gateway 回归 |
|---|---|---|---|
| IoTDB 双模型 | 连接串、模型互斥、属性、类型、标识符、literal | Tree/Table schema、Tablet、Record、查询 | Tree/Table 默认模式、自定义 SQL、连接测试 |
| QuestDB 原生化 | schema、CSV 编码、拒绝计数、溢出、异常脱敏 | `/exec`、`/imp`、TTL、分页和时间过滤 | 字符串/数值写入、分页、时间范围、自定义 SQL |
| TDengine 原生化 | options、协议、row reader、类型、write result | Native/WS、stable/subtable、STMT/Schemaless、TMQ | 默认 writer、自定义 SQL、分组、分页、序列和 KEEP |
| Gateway capability | 非关系型 writer 不创建 OrmClient | 三库启动/关闭和连接恢复 | QueryOnly、CacheDB 确认、释放和后台任务关闭 |
| TORM 核心清理 | 无旧类型/枚举引用的结构测试 | 四种关系型数据库完整集成 | SQL writer 行为无回归 |

发布结论必须列出容器镜像、容器名、端口、连接配置位置、测试命令、通过/失败/跳过数量和耗时。只要任一必需真实数据库用例未运行或失败，就不得写“全部完成”。

## 现状评估

### TORM 的扩展边界

`IDbProvider` 要求每个数据库实现 ADO.NET 连接、参数、SQL 构建器、类型绑定，以及 Queryable、Insertable、Deletable、Updatable、Savable、BulkCopy 等工厂：

- `src/TORM/Ado/DbProvider/IDbProvider.cs:18`
- `src/TORM/Ado/DbProvider/IDbProvider.cs:28`
- `src/TORM/Ado/DbProvider/IDbProvider.cs:65`
- `src/TORM/Ado/DbProvider/IDbProvider.cs:100`
- `src/TORM/Ado/DbProvider/IDbProvider.cs:110`
- `src/TORM/Ado/DbProvider/IDbProvider.cs:140`

通用 `AdoProvider` 会持有一个 `DbConnection`，在执行命令时设置 `DbTransaction` 并加入参数：

- `src/TORM/Ado/AdoProvider.cs:75`
- `src/TORM/Ado/AdoProvider.cs:103`
- `src/TORM/Ado/AdoProvider.cs:203`
- `src/TORM/Ado/AdoProvider.cs:235`

通用 Insertable 默认会开启事务并使用参数化 SQL：

- `src/TORM/Insertable/InsertableProvider.cs:168`
- `src/TORM/Insertable/InsertableProvider.cs:182`
- `src/TORM/Insertable/InsertableProvider.cs:522`

因此，IoTDB 接入的核心难点不是增加一个 SQL 方言，而是 TORM 的关系型语义与 IoTDB 的时序写入模型不完全相同。

### 仓库中可复用的参照

`TORM.QuestDb` 已经采用“有限能力 Provider”的方式，只开放 CodeFirst 和 BulkCopy，其余入口显式抛出 `NotSupportedException`：

- `src/TORM.QuestDb/Ado/DbProvider/QuestDbProvider.cs:18`
- `src/TORM.QuestDb/Ado/DbProvider/QuestDbProvider.cs:41`
- `src/TORM.QuestDb/Ado/DbProvider/QuestDbProvider.cs:53`
- `src/TORM.QuestDb/Ado/DbProvider/QuestDbProvider.cs:73`

QuestDB 的 BulkCopy 也是按时序库协议单独实现，而不是复用通用 SQL 批量插入：

- `src/TORM.QuestDb/BulkCopy/QuestDbBulkCopyProvider.cs:22`
- `src/TORM.QuestDb/BulkCopy/QuestDbBulkCopyProvider.cs:42`
- `src/TORM.QuestDb/BulkCopy/QuestDbBulkCopyProvider.cs:113`

ThingsGateway 当前已经把 QuestDB、TDengine 和自定义宽表交给插件 writer 工厂，SQL 系数据库才走内置 writer：

- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Application/Driver/DataForward/Storage/IDataRecordForwardTarget.cs:101`
- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Application/Driver/DataForward/Storage/DataRecordForwardTargets.cs:553`
- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Plugin/HisData/HisDataForwardWriterFactory.cs:20`

TDengine writer 也采用原生 SQL/批量写入和自定义查询，说明这条路径符合当前项目的边界：

- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Plugin/HisData/TDengineHisDataForwardWriter.cs:24`
- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Plugin/HisData/TDengineHisDataForwardWriter.cs:267`
- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Plugin/HisData/TDengineHisDataForwardWriter.cs:326`

Gateway 已有的自定义 SQL writer 支持自定义建表、插入、删除 SQL、变量分组、占位符和分页字典查询，但它依赖关系库参数和 `OrmClient`：

- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Plugin/HisData/CustomSqlHisDataForwardWriter.cs:26`
- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Plugin/HisData/CustomSqlHisDataForwardWriter.cs:182`
- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Plugin/HisData/CustomSqlHisDataForwardWriter.cs:210`
- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Plugin/HisData/CustomSqlHisDataForwardWriter.cs:318`
- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Application/Model/HisDataCustomTemplateConfig.cs:18`

## Apache IoTDB 能力与依赖判断

评估基线使用 NuGet 的 `Apache.IoTDB` 2.0.8。官方 C# Native API 同时提供树模型 `SessionPool` 和表模型 `TableSessionPool`：前者支持 `InsertRecordAsync`、`InsertTabletAsync`，后者支持 `InsertAsync(Tablet)`；两者都支持查询和非查询 SQL、连接池、节点列表、压缩与超时配置，默认 RPC 端口为 6667。

树模型与 TGRuntime 的设备/变量运行态关系更自然：设备对应一个稳定的 device path，变量对应该设备下的 measurement，采集时间是时间轴；查询一个设备或一组设备时可以直接使用路径前缀和通配规则。表模型则更适合历史记录、报表或自定义宽表等行式数据。

官方 IoTDB 2.0 表模型提供：

- 数据库和表的 `CREATE/ALTER/DROP`；
- `TIME`、`TAG`、`ATTRIBUTE`、`FIELD` 四类列；
- 多行 INSERT、Tablet 批量插入、UPDATE、DELETE（本方案只使用 INSERT、DELETE 和 SELECT）；
- `SELECT`、聚合、`ORDER BY`、`LIMIT/OFFSET` 等查询能力。

参考资料：

- [Apache.IoTDB 2.0.8 NuGet](https://www.nuget.org/packages/Apache.IoTDB/2.0.8)
- [Apache IoTDB C# Native API](https://iotdb.apache.org/UserGuide/latest-Table/API/Programming-CSharp-Native-API_apache.html)
- [IoTDB 2.0 表模型元数据](https://iotdb.apache.org/UserGuide/latest-Table/SQL-Manual/SQL-Metadata-Operations_apache.html)
- [IoTDB 2.0 数据增删改](https://iotdb.apache.org/UserGuide/latest-Table/SQL-Manual/SQL-Data-Addition-Deletion_apache.html)
- [Apache IoTDB C# 客户端源码](https://github.com/apache/iotdb-client-csharp)
- [Apache.IoTDB.Data `IoTDBCommand`](https://github.com/apache/iotdb-client-csharp/blob/master/src/Apache.IoTDB.Data/IoTDBCommand.cs)
- [TDengine Supertables](https://docs.tdengine.com/tdengine-sql/ddl/stable/)
- [TDengine Tables and Subtables](https://docs.tdengine.com/tdengine-sql/ddl/table/)
- [TDengine Data Ingestion](https://docs.tdengine.com/tdengine-sql/data-write/insert/)
- [TDengine Data Deletion](https://docs.tdengine.com/tdengine-sql/data-write/delete/)
- [TDengine C# Client Library](https://docs.tdengine.com/cloud/programming/client-libraries/csharp/)
- [QuestDB CREATE TABLE](https://questdb.com/docs/query/sql/create-table.md)
- [QuestDB INSERT](https://questdb.com/docs/query/sql/insert.md)
- [QuestDB TRUNCATE TABLE](https://questdb.com/docs/query/sql/truncate.md)
- [QuestDB Data retention / DROP PARTITION](https://questdb.com/docs/operations/data-retention.md)
- [QuestDB Delivery semantics](https://questdb.com/docs/concepts/delivery-semantics.md)
- [QuestDB REST API](https://questdb.com/docs/connect/compatibility/rest-api.md)
- [IoTDB Docker 部署](https://iotdb.apache.org/UserGuide/latest/Deployment-and-Maintenance/Deployment/Docker-Deployment_apache.html)
- [TDengine Docker 部署](https://docs.tdengine.com/quick-start/download-and-install/docker/)
- [QuestDB Docker 快速开始](https://questdb.com/docs/getting-started/quick-start.md)

### 官方文档核对结果

以下结论来自 2026-08-30 访问到的官方文档，区分“数据库原生能力”和“本方案的 Gateway 适配约定”：

| 数据库 | 官方确认的原生能力 | 对本方案的影响 |
|---|---|---|
| IoTDB 2.0 | C# `SessionPool`/`TableSessionPool`；树模型 Record/Tablet；表模型 `TIME/TAG/ATTRIBUTE/FIELD`、Tablet、SQL DDL/DML | 双模式必须由 `Model=tree|table` 显式选择；不能用普通关系库 ADO 代替 Native API |
| TDengine 3.4.x | Supertable 必须有时间主列和至少一个 TAG；子表通过 `USING ... TAGS (...)` 创建；超级表查询覆盖所有子表；官方 C# Connector 支持 SQL、STMT 和参数绑定 | “每分组一个子表”是本方案对采集点的约定，要求同组共享超级表 schema；子表名必须稳定，查询从超级表完成 |
| QuestDB 当前文档 | `CREATE TABLE` 支持 designated timestamp、PARTITION、WAL、TTL、DEDUP UPSERT KEYS；SQL 支持 INSERT/UPDATE；REST/ILP/PGWire 可用 | Gateway 历史 writer 只使用 INSERT、清理和 SELECT；去重可由用户在 `CustomInitSQL` 显式配置，但不等于 TORM Savable/事务 |

两条实现约定需要特别标注：

- TDengine 官方推荐“一个采集点一张子表”，本方案把一个 Gateway `GroupMode` 分组定义为一个采集点；这不是数据库自动提供的“分组表”功能，必须由 writer 维护分组键、子表创建和稳定命名。
- QuestDB 官方 `DEDUP UPSERT KEYS` 必须包含 designated timestamp，且只能在 WAL 表上工作；方案不自动推导去重键，是否启用由自定义建表 SQL 明确决定。
- TDengine 官方 C# 文档以 `TDengine.Connector` 为当前连接器并展示 STMT/参数绑定；仓库当前默认 writer 使用自有 `TORM.TaosData` ADO 封装，因此 P0 必须验证两者与 TDengine 服务端的协议和类型行为，不直接把 NuGet 连接器替换进现有插件。

### 不建议直接使用 `Apache.IoTDB.Data` 作为 TORM ADO 后端

`Apache.IoTDB.Data` 虽然实现了 `System.Data.Common`，但当前实现存在两个直接影响 TORM 的问题：

1. `IoTDBCommand.ExecuteReader` 在参数集合被创建时进入未完成的绑定路径并抛出 `NotSupportedException`；
2. ADO 连接默认按树模型创建 Session，不能直接获得表模型 `TableSessionPool` 的写入语义，而且树模型的高性能 Tablet API 也不通过普通 `DbCommand` 暴露。

TORM 的 `AdoProvider` 即使没有业务参数，也可能传入空参数数组；因此仅把 `IoTDBConnection` 填入通用 ADO 流程不能解决问题。推荐直接依赖 `Apache.IoTDB` Native API，在 TORM 扩展内按配置选择 SessionPool 或 TableSessionPool，并分别控制路径/表元数据和 Tablet 写入。只有在完成自有 `SessionDataSet -> DbDataReader` 适配后，才考虑支持通用 Queryable。

## 推荐架构

### 第一阶段：双模式 Native API + 明确能力边界

新增独立包 `TORM.IoTDB`，但先不修改 TORM 核心 `DatabaseType`，提供统一入口和两套模型实现：

```text
TORM/src/TORM.IoTDB/
├─ IoTdbModel.cs                  # Tree/Table 模式枚举和强校验
├─ IoTdbClient.cs                 # 根据 Model 路由到树/表客户端
├─ IoTdbConnectionStringBuilder.cs # 当前版本唯一连接串格式
├─ IoTdbTreeClient.cs             # SessionPool、设备路径和 measurement
├─ IoTdbTableClient.cs            # TableSessionPool、表和列类别
├─ IoTdbTreeSchema.cs             # 设备路径、measurement 和数据类型元数据
├─ IoTdbTableSchema.cs            # TIME/TAG/ATTRIBUTE/FIELD 元数据
├─ IoTdbTreeCodeFirst.cs          # 存储组/时间序列或模板初始化
├─ IoTdbTableCodeFirst.cs         # CREATE DATABASE/TABLE、ALTER ADD COLUMN
├─ IoTdbTreeTabletWriter.cs       # 运行态变量 -> 树模型 Tablet/Record
├─ IoTdbTableTabletWriter.cs      # 行实体 -> 表模型 Tablet
├─ IoTdbQueryClient.cs             # 两种模型的 SessionDataSet 读取
└─ Attributes/
   ├─ IoTdbDeviceAttribute.cs
   ├─ IoTdbMeasurementAttribute.cs
   ├─ IoTdbTableAttribute.cs
   └─ IoTdbColumnAttribute.cs
```

该阶段的公开能力：

- `InitDatabaseAsync`、`InitDeviceSchemaAsync<T>`、`InitTableAsync<T>`；
- 树模型的 `InsertTabletAsync<T>`、`InsertRecordAsync<T>`，表模型的 `InsertAsync<T>`；
- `ExecuteQueryAsync`、`ExecuteNonQueryAsync`；
- 连接池、取消、超时、重连、TLS 和日志。

该阶段不公开或明确禁止：

- TORM 通用 `Insertable/Updatable/Deletable/Savable`；
- `UseTranAsync` 的事务承诺；
- `BulkMerge/Upsert`；
- `OrmIndex`、`IsIdentity` 和关系型主键语义；
- TORM 按月/周物理分表；
- 在树模型模式下使用表模型的 TAG/ATTRIBUTE/FIELD 替代设备路径；
- 在表模型模式下使用树模型 path/measurement 替代表列类别。

### 第二阶段：有限 Provider（有统一 `OrmClient` 需求时）

如果确实需要 `new OrmClient(new ConnectionConfig { DatabaseType = ... })`，再新增：

```text
TORM/src/TORM.IoTDB/
├─ IoTdbProvider.cs                # 按 Model 路由的有限 Provider
├─ IoTdbAdoProvider.cs
├─ IoTdbSessionDataReader.cs
├─ IoTdbTreeSqlBuilder.cs
├─ IoTdbTableSqlBuilder.cs
├─ IoTdbDbBind.cs
├─ IoTdbTreeMaintenance.cs
├─ IoTdbTableMaintenance.cs
└─ IoTdbBulkCopyProvider.cs
```

同时：

1. 在 `DatabaseType` 末尾增加 `IoTDB`，不调整现有枚举值；
2. 在 `ModuleInitializerGenerator` 增加 `TORM.IoTDB -> IoTdbProvider` 注册映射；
3. Provider 根据 `Model` 只把已验证的 Queryable、CodeFirst 和 BulkCopy 暴露给 `OrmClient`；
4. 未实现的工厂方法继续显式抛出 `NotSupportedException`，不要返回看似可用但语义不正确的通用实现。

## 数据模型映射

### Gateway 树模型映射

TGRuntime 的设备和变量应映射为稳定 ID 路径，不直接使用可变的显示名称：

```csharp
[IoTdbDevice("root.thingsgateway.device_{DeviceId}")]
public sealed class DeviceMeasurements
{
    [IoTdbMeasurement("v_{VariableId}", DataType = IoTdbDataType.DOUBLE)]
    public double Value { get; set; }

    [IoTdbMeasurement("online", DataType = IoTdbDataType.BOOLEAN)]
    public bool IsOnline { get; set; }

    [IoTdbTimestamp]
    public DateTime CollectTime { get; set; }
}
```

实际实现中，`DeviceId` 和 `VariableId` 应由 writer 从 `VariableBasicData.DeviceId`、`VariableBasicData.Id` 组合出路径；`Name` 只作为外部显示元数据，不作为物理路径的唯一标识。变量重命名不应导致历史序列迁移。

树模型映射规则建议固定为：

| CLR 类型 | IoTDB 类型 | 说明 |
|---|---|---|
| `bool` | `BOOLEAN` | 直接映射 |
| `int/short/byte` | `INT32` | 无符号类型需显式范围检查 |
| `long` | `INT64` | 适合作为设备或变量标识字段 |
| `float/double` | `FLOAT/DOUBLE` | 统一使用 `DOUBLE` 时需评估存储量 |
| `decimal` | `DOUBLE` 或 `TEXT` | `DOUBLE` 有精度损失，需由变量数据类型策略显式选择 |
| `string/char/enum` | `STRING` | 枚举默认字符串，禁止隐式双写 |
| `DateTime/DateTimeOffset` | 时间轴 `TIMESTAMP` | 统一转 UTC 毫秒，时区只在边界层处理 |
| `byte[]` | `BLOB` | 两种模式分别验证服务端版本能力 |
| JSON/复杂对象 | `STRING` | 使用 System.Text.Json 序列化 |

模型约束：

- 每个 device path 下的 measurement 类型必须稳定；变量类型变更时创建新 measurement 或显式执行 schema 变更；
- 物理路径使用 `deviceId`、`variableId` 等稳定 ID，设备名和变量名放元数据表或 Gateway 配置库；
- 不把 `OrmIndex`、自增列或关系型主键概念映射到树模型；
- 每个写入点只有一个事件时间；`CreateTime` 可以作为独立 measurement，但不能代替 `CollectTime`；
- 字符串、数值、布尔变量不要塞进同一个 measurement，避免类型漂移。

### 表模型映射

表模型实体使用独立的 `IoTdbTableAttribute` 和 `IoTdbColumnAttribute`，明确声明 `TIME/TAG/ATTRIBUTE/FIELD`，并由 `TableSessionPool` 写入。表模型适用于历史宽表、自定义报表和 Gateway 自定义 SQL 模式，不复用树模型的 device path 元数据。

```csharp
[IoTdbTable("history_number")]
public sealed class HistoryNumberRow
{
    [IoTdbColumn("time", IoTdbColumnCategory.Time)]
    public DateTime CollectTime { get; set; }

    [IoTdbColumn(Category = IoTdbColumnCategory.Tag)]
    public long VariableId { get; set; }

    [IoTdbColumn(Category = IoTdbColumnCategory.Field)]
    public double Value { get; set; }
}
```

树模型实体和表模型实体建议使用不同的映射属性；若业务对象需要复用，必须在配置层明确选择对应 resolver，发现属性不匹配时直接报错。

## 能力矩阵

| TORM 能力 | IoTDB 2.0 树模型 | IoTDB 2.0 表模型 | 方案结论 |
|---|---|---|---|
| CodeFirst | 存储组、时间序列、模板 | CREATE/ALTER/DESCRIBE 表 | 两套独立 CodeFirst |
| BulkInsert | Tablet/Record，按 device path | TableSessionPool Tablet，按行批次 | 两套独立 writer |
| Query | 路径 SQL + SessionDataSet | 表 SQL + SessionDataSet | 先显式查询，后接有限 Queryable |
| Gateway 自定义 SQL | 不作为树模型自动模式 | 支持自定义建表/插入/删除 SQL 和分页查询 | 仅由表模型专用 writer 承接 |
| 普通 Insertable | 不符合“实体 = 一行” | 可用 SQL，但参数/事务契约仍需验证 | 第一阶段不开放通用 Insertable |
| Update/Delete | 按路径/时间操作 | 表模型支持 SQL DML | 先提供原生 API，Provider 后续白名单化 |
| Savable/Upsert | 无关系型唯一键冲突契约 | 无通用 Upsert 契约 | 不支持 |
| BulkMerge | 依赖 Upsert 或事务 | 依赖 Upsert 或事务 | 不支持 |
| Transaction | 客户端不能提供真正回滚 | 客户端不能提供真正回滚 | `UseTranAsync` 必须拒绝 |
| Index | 路径、模板和时间分区 | TAG 和时间分区 | `OrmIndex` 显式不支持 |
| SplitTable | IoTDB 自带时间分区和 TTL | IoTDB 自带时间分区和 TTL | 关闭 TORM 物理分表 |
| AOT | Native API 依赖 Thrift | Native API 依赖 Thrift | 两种模式分别做裁剪/AOT 验收 |

## BulkCopy 实现要点

`IoTdbBulkCopyProvider<T>` 应继承 TORM 的 `BulkCopyProvider<T>`，但只复用实体元数据和批次配置，不复用通用 SQL 插入流程。具体按 `Model` 分两条路径：

#### 树模型

1. 固化 device path、measurement 顺序和 IoTDB 数据类型；
2. 取出时间列，转换为 UTC 毫秒时间戳；
3. 同一 device path 的多变量按时间窗口分组，构造树模型 `Tablet(deviceId, measurements, dataTypes, values, timestamps)`；
4. 变量更新不同步时使用空值位图或 Record 写入，不能填充魔法默认值；
5. 按 `BatchSize` 和设备分组调用 `SessionPool.InsertTabletAsync` 或 `InsertRecordsOfOneDeviceAsync`；
6. 只在服务端返回成功后确认队列；网络超时后的重试必须记录批次标识，避免出现重复数据而无法追踪；
7. `BulkUpdateAsync`、`BulkMergeAsync` 直接抛出不支持异常。

#### 表模型

1. 固化表名、列顺序、列类别和 IoTDB 数据类型；
2. 取出 `TIME` 列，转换为 UTC 毫秒时间戳；
3. 构造表模型 `Tablet(tableName, columnNames, columnCategories, dataTypes, values, timestamps)`；
4. 按 `BatchSize` 调用 `TableSessionPool.InsertAsync`；
5. 同样不提供通用 `BulkUpdateAsync`、`BulkMergeAsync` 和事务保证。

不建议采用 REST 作为主写入路径：IoTDB REST 服务默认关闭，并有额外 JSON 编解码和服务端行数限制。REST 可以作为部署方明确选择的独立传输方案，但不做 Native API 的隐式回退。

## 连接与资源管理

TORM 扩展应定义一套当前版本唯一连接串格式，`Model` 必填且只能是 `tree` 或 `table`：

```text
DataSource=127.0.0.1;Port=6667;Username=root;Password=root;
Model=tree;RootPath=root.thingsgateway;PoolSize=8;FetchSize=1024;
Compression=false;ZoneId=Asia/Shanghai;ConnectionTimeoutInMs=500;
PoolWaitTimeoutInMs=10000;UseSSL=false;CertificatePath=
```

表模型配置示例：

```text
DataSource=127.0.0.1;Port=6667;Username=root;Password=root;
Model=table;Database=thingsgateway;PoolSize=8;FetchSize=1024;
Compression=false;ZoneId=Asia/Shanghai;ConnectionTimeoutInMs=500;
PoolWaitTimeoutInMs=10000;UseSSL=false;CertificatePath=
```

`Model` 解析后一次性绑定客户端和 resolver，运行期间不允许切换；树模型必须配置 `RootPath`，表模型必须配置 `Database`，缺失、拼写错误或模型属性不匹配直接失败。

对于 ThingsGateway，建议在 `HisDataForwardProperty` 中增加显式的 `IoTdbModel`（Tree/Table）动态配置，由 writer 将其转换为 `IoTdbConnectionOptions`；不要让用户通过连接字符串和其他字段重复指定模型。TORM 独立调用可以使用连接串中的 `Model`，Gateway writer 则以目标属性中的 `IoTdbModel` 为唯一来源。

实现要求：

- `IoTdbClient` 根据 `Model` 持有树模型 SessionPool 或表模型 TableSessionPool，`CopyNew` 创建独立客户端或独立池，不能共享单个不可并发 Session；
- `Dispose/DisposeAsync` 必须等待查询结果关闭后再释放池；
- 连接池大小、RPC 压缩、连接超时、池等待超时和查询超时分别配置；
- 开启 TLS 时必须校验证书，禁止接受所有证书；
- 用户名、密码和完整连接串不得写入 SQL 日志；
- 固定客户端与服务端兼容矩阵，不能用新客户端自动连接旧服务端。

## ThingsGateway 接入方案

### 历史数据 writer

现有入口已经为非 SQL 时序数据库预留扩展：

1. 在 `HisDataDatabaseType` 末尾增加 `IoTDB`，并在目标属性中增加 `IoTdbModel`；
2. 在 `DataRecordForwardTargets.CreateWriter` 中把 IoTDB 路由给 `IHisDataForwardWriterFactory`；
3. 在插件中按模式新增 `IoTdbTreeHisDataForwardWriter`、`IoTdbTableHisDataForwardWriter` 和 `IoTdbTableCustomSqlHisDataForwardWriter`；
4. `Model=tree` 时，`InitTableAsync` 创建存储组、设备路径下的 measurement/schema template 和 TTL；
5. `Model=table` 时，`InitTableAsync` 创建数据库、历史数值表、历史字符串表和 TTL；
6. `WriteDataAsync` 按配置选择树模型的 device path/measurement Tablet，表模型的行 Tablet，或表模型自定义 INSERT SQL；
7. `QueryHisDataAsync`、`QueryHisNumberDataAsync` 和数值序列查询按配置使用对应 SQL/聚合；`CustomSqlEnable` 时由自定义表 writer 返回字典分页数据；
8. 树模型的变量名称、单位等元数据继续由 Gateway 配置库维护；表模型可使用 ATTRIBUTE，但不让两套 schema 自动互转；
9. 两种 IoTDB 模式第一阶段都不加入现有可靠历史镜像和幂等 Upsert 白名单，除非先定义可验证的去重键与重试语义。

现有 TDengine writer 的工厂和批量写入实现可作为直接参照：

- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Plugin/HisData/HisDataForwardWriterFactory.cs:23`
- `ThingsGateway/ThingsGatewayRuntime/src/ThingsGatewayRuntime.Plugin/HisData/TDengineHisDataForwardWriter.cs:326`

### Gateway 自定义 SQL 模式总规范

当 `CustomSqlEnable=true` 时，必须根据数据库和模型创建专用 writer。IoTDB 仅允许表模型进入该模式：

```text
DbType=IoTDB
Model=table
CustomSqlEnable=true
```

建议新增 `IoTdbTableCustomSqlHisDataForwardWriter`、`TDengineCustomSqlHisDataForwardWriter` 和 `QuestDbCustomSqlHisDataForwardWriter`，不要直接复用 `CustomSqlHisDataForwardWriter`。三个 writer 可以复用现有的模板配置和业务语义：

- `CustomInitSQL`：由对应 writer 执行目标数据库的建表/超级表 SQL；
- `CustomInsertSQL`：由对应 writer 执行目标数据库的 INSERT SQL；
- `CustomDeleteSQL`：由对应 writer 执行目标数据库的清理 SQL（TDengine 用 DELETE，QuestDB 用 DROP PARTITION/TRUNCATE/TTL 等合法语句）；
- `GroupMode`、`GroupTimeWindowMs`：沿用现有变量分组和时间窗口；
- `VariableName`、`DefaultValue`、`IsRequired`：沿用列值映射和默认值；
- `QueryCustomSqlDataAsync`、`GetCustomSqlColumns`：返回宽表分页数据和列定义。

这里的“自定义 SQL 模式”特指 `CustomSqlEnable + CustomTemplateConfig`。`BigTextScriptHistoryTable` 是另一套动态脚本能力，当前脚本会调用 TORM 的 `DBInit/DBSavable` 和关系库参数；TDengine/QuestDB 现有脚本路径与自定义 SQL 也必须互斥。三种时序后端都应在 `CustomSqlEnable=true` 且同时配置动态脚本时直接报配置错误，不得选择一个分支静默覆盖另一个分支。IoTDB 若未来需要脚本能力，应另行设计 IoTDB 专用脚本 API。

Gateway 历史自定义 SQL 的当前功能闭环是：**初始化、插入、保留期清理、查询**，明确不包含修改历史行。历史记录是追加型数据，当前 `HisDataForwardWriterBase` 没有通用 UPDATE 生命周期，`HisDataCustomTemplateConfig` 也没有 `CustomUpdateSQL`；因此本方案不新增跨数据库 UPDATE 契约，不把它伪装成 TORM `Updatable/Savable`，也不为历史行更新设计验收项。

但底层执行必须改为各自数据库语义：

#### IoTDB 表模型

1. 自动建表 SQL 使用 `TIME/TAG/ATTRIBUTE/FIELD`，禁止生成关系库的 `UNIQUE`、`NULL`、`ON CONFLICT` 等语法；
2. `HisDataCustomColumnItem` 增加 IoTDB 表列类别（默认 `FIELD`），或在 IoTDB 专用模板中显式提供类别；
3. 用户自定义 SQL 通过 `TableSessionPool.ExecuteNonQueryStatementAsync` 执行；
4. 由于 `Apache.IoTDB.Data` 参数化路径不可用，模板参数不能直接作为 `DbParameter` 发送，必须由受控的 IoTDB 字面量编码器渲染，完成字符串、时间、布尔、数值和空值转义；
5. 自定义 INSERT SQL 存在时按分组执行 SQL，优先保证语义；没有自定义 INSERT SQL 时才使用表模型 Tablet 批量写入；
6. 自定义删除 SQL 和默认按保留天数删除都使用 IoTDB 表模型的 `DELETE FROM ... WHERE time ...` 语法；
7. 自定义查询使用 `SELECT COUNT(*)`、`SELECT *`、白名单排序字段和 `LIMIT/OFFSET`，结果通过 `SessionDataSet` 映射为 `Dictionary<string, object>`；
8. 自定义 SQL 模式不承诺事务、Upsert 或关系库唯一约束，用户 SQL 使用 IoTDB 支持的当前语法自行负责一致性。

模板示例（IoTDB 表模型）：

```sql
-- CustomInitSQL
CREATE TABLE IF NOT EXISTS {TableName} (
  {TimeColumn} TIMESTAMP TIME,
  device_name STRING TAG,
  temperature DOUBLE FIELD,
  is_online BOOLEAN FIELD
) WITH (TTL = 31536000000)

-- CustomInsertSQL
INSERT INTO {TableName} ({TimeColumn}, device_name, temperature, is_online)
VALUES ({TimeParam}, @DeviceName, @temperature, @IsOnline)

-- CustomDeleteSQL
DELETE FROM {TableName}
WHERE {TimeColumn} < @cutoffTime
```

其中 `{TableName}`、`{TimeColumn}`、`{TimeParam}` 等是 Gateway 模板占位符；`@DeviceName`、`@temperature`、`@IsOnline`、`@cutoffTime` 是 writer 内部参数名，必须经过 IoTDB 字面量编码器渲染后再执行，不能直接交给 `DbParameter`。

#### TDengine（Taos）自定义 SQL

TDengine 的自定义 SQL 模式必须改掉当前“每个变量一个子表”的默认写法：

- 超级表仍由 `CustomInitSQL` 或自动 schema 初始化创建；
- 超级表第一列必须是 `TIMESTAMP` 主时间列，至少包含一个 TAG，且同一超级表下所有子表共享列和 TAG schema；
- `GroupMode` 决定子表归属：`CollectGroup`、`DeviceName`、`Remark1..5` 各自形成一个稳定分组；
- 每个分组只创建一个子表，子表名由“目标表名 + 规范化分组键的稳定哈希”生成，建议使用固定长度的小写 SHA-256 前缀，不能直接拼接未校验的设备名或变量名；
- `GroupTimeWindowMs` 只用于把同一分组的数据聚合成行，不参与子表命名，因此不会产生“每个时间窗口一个子表”；
- `GroupMode=None` 使用当前目标的一个固定默认子表，不再退化为每变量子表；
- 子表首次出现时执行 `CREATE TABLE IF NOT EXISTS <subtable> USING <stable> TAGS (...)`，随后所有该分组变量写入同一子表；
- 查询统一从超级表读取，保留 TDengine 的 TAG 列和分组信息，不逐个枚举子表；
- 自定义 INSERT SQL 支持 `{StableName}`、`{SubTableName}`、`{Tags}` 等 TDengine 专用占位符，值参数仍通过 TDengine 参数或受控字面量传入；
- 自定义 DELETE SQL 以超级表和时间条件为主，TDengine 官方 DELETE 的 WHERE 只支持第一列时间主键条件，禁止让用户输入直接成为子表标识符；
- 时间值应使用驱动的时间类型或与数据库 precision 一致的整数时间戳，不能混用秒、毫秒、微秒和纳秒；
- 保留策略使用数据库/超级表的 `KEEP` 语义，不能把 QuestDB 的 `TTL` SQL 直接套用到 TDengine。

建议的 TDengine 自定义模板形态：

```sql
-- CustomInitSQL：创建超级表
CREATE STABLE IF NOT EXISTS {StableName} (
  ts TIMESTAMP,
  temperature DOUBLE,
  is_online BOOL
) TAGS (group_key VARCHAR(128))

-- 可按目标保留策略在超级表上配置 KEEP，值不能超过数据库 KEEP

-- 每个分组首次出现时由 writer 执行
CREATE TABLE IF NOT EXISTS {SubTableName}
USING {StableName} TAGS (@GroupKey)

-- CustomInsertSQL：写入当前分组子表
INSERT INTO {SubTableName} (ts, temperature, is_online)
VALUES (@Time, @temperature, @IsOnline)
```

这是“一个分组一个子表”的关键约束：分组键必须稳定、可审计、可复现；重试和重启不能产生新的子表名。

#### QuestDB 自定义 SQL

QuestDB 没有 TDengine 式超级表/子表层级，自定义 SQL 模式保持单表宽表：

- `CustomInitSQL` 执行 QuestDB `CREATE TABLE`、时间戳、分区和 TTL 定义；
- `GroupMode` 和 `GroupTimeWindowMs` 只负责把变量聚合为行，不创建子表；
- `CustomInsertSQL` 和分页查询使用 QuestDB SQL；`CustomDeleteSQL` 只能使用 QuestDB 当前支持的清理语句，例如 `ALTER TABLE ... DROP PARTITION` 或 `TRUNCATE TABLE`，不能使用关系库常见的 `DELETE FROM`；
- 自定义 SQL 直接复用现有 TORM `QuestDbClient` 的 REST SQL 能力和连接配置，不把 QWP 客户端作为接入前置条件；
- 自定义 SQL 使用 QuestDB 专用字面量，不能走关系库 `DbParameter` 路径；
- `CustomInitSQL` 可以显式配置 `DEDUP UPSERT KEYS (timestamp, group_key, ...)`，但必须同时满足 designated timestamp/WAL 约束；不能自动生成关系库 `UNIQUE`、`ON CONFLICT` 或自增主键语义；
- QuestDB 原生 UPDATE 不纳入 Gateway 历史 writer；尤其 designated timestamp 不能被更新；
- TTL 只能建立在分区表上，TTL 单位和按整分区清理的行为必须在配置校验中说明；官方还限制不能删除最近分区，因此按天清理不能简单翻译成逐行 DELETE。

路由规则应调整为：

```text
IoTDB + tree  + CustomSqlEnable=false -> IoTdbTreeHisDataForwardWriter
IoTDB + table + CustomSqlEnable=false -> IoTdbTableHisDataForwardWriter
IoTDB + table + CustomSqlEnable=true  -> IoTdbTableCustomSqlHisDataForwardWriter
IoTDB + tree  + CustomSqlEnable=true  -> 配置错误（当前版本不支持）
TDengine + CustomSqlEnable=false       -> TDengineHisDataForwardWriter（每变量一个子表）
TDengine + CustomSqlEnable=true        -> TDengineCustomSqlHisDataForwardWriter（每分组一个子表）
QuestDB + CustomSqlEnable=false        -> QuestDbHisDataForwardWriter
QuestDB + CustomSqlEnable=true         -> QuestDbCustomSqlHisDataForwardWriter
```

现有 `DataRecordForwardTargets` 已经会把 `CustomSqlEnable` 目标交给 `IHisDataForwardWriterFactory`；需要补的是 IoTDB、TDengine、QuestDB 三个显式分支和专用 writer，不能让未知数据库类型落入 `CustomSqlHisDataForwardWriter` 当前的 SQL Server 默认映射。若目标本身是 IoTDB，还应把 IoTDB 加入非关系库 writer 的路由条件。

factory 的判断顺序应先判断数据库专用的 `CustomSqlEnable` 分支，再判断各数据库的默认 writer；否则当前 QuestDB/TDengine 的固定分支会先命中，导致 `CustomSqlEnable` 被忽略。

### 不建议的接入方式

- 不要把 IoTDB 连接串填入 `DatabaseUtil.GetDb` 后走 `SqlHisDataForwardWriter`；
- 不要为了复用通用 `Queryable` 把所有 IoTDB 操作伪装成关系型表；
- 不要把 IoTDB 的本地状态事务当成可回滚事务；
- 不要把 IoTDB 的 TTL 和时间分区继续实现成大量 TORM 物理分表；
- 不要在 `Model` 配置之外自动探测、双读或双写另一种模型；
- 不要让同一个实体在树模型和表模型之间静默切换 resolver。

## 分阶段落地

### P0：协议和数据模型 PoC

- 固定 IoTDB 服务端和 `Apache.IoTDB` 客户端版本为 2.0.8；
- 分别用树模型和表模型完成建库、schema/table、增加 measurement/列、Tablet 插入和查询；
- 表模型额外验证 `CustomSqlEnable` 的自定义建表、插入、删除、占位符渲染、变量分组和分页查询；
- TDengine 额外验证“每个分组一个子表”、重启/重试后的子表名稳定性和超级表查询；
- QuestDB 额外验证自定义建表、插入、`DROP PARTITION`/`TRUNCATE TABLE`/TTL 清理、占位符渲染和分页查询；
- 覆盖空值、乱序时间戳、UTC/东八区、字符串引号、JSON、超时和断线重连；
- 对比两种模型各自的 Tablet 吞吐、延迟、内存和 GC，不拿一个模型的结果替代另一个模型的验收。

### P1：TORM.IoTDB 扩展

- 实现连接串解析和 `Model` 校验；
- 实现树/表两套 SessionPool 生命周期、元数据和 CodeFirst；
- 实现 `IoTdbTreeTabletWriter<T>` 与 `IoTdbTableTabletWriter<T>`；
- 抽取 IoTDB 两种模式共用的连接、读取和参数边界；
- 提供显式 Native 查询 API；
- 补齐日志、取消、TLS、重试和批次统计；
- 明确所有不支持的 TORM 能力和异常消息。

### P2：ThingsGateway 插件

- 增加历史数据库枚举和 UI 配置；
- 接入 writer factory；
- 完成两种模式的 schema 初始化、写入、分页查询、曲线聚合和 TTL 清理；
- 实现 IoTDB 表模型、TDengine、QuestDB 三套自定义 SQL writer；
- 抽取三种 Gateway writer 共用的分组键、时间窗口、标识符校验和模板参数渲染边界；
- 完成表模型自定义 SQL 宽表的初始化、写入、查询和保留期清理；
- 允许 IoTDB 表模型、TDengine、QuestDB 开启 `CustomSqlEnable`；
- TDengine 自定义模式按分组创建子表，禁止恢复为每变量子表；
- 把 IoTDB 目标排除出现有关系库可靠镜像/幂等流程，直到去重方案通过验收。

### P3：统一 `OrmClient`（可选）

- 只有在 P0-P2 的能力和性能满足目标后，才增加 `DatabaseType.IoTDB`；
- 实现 `SessionDataSet -> DbDataReader`，再接有限 Queryable；
- 仅开放已验证的 CodeFirst、BulkCopy 和基础查询；
- 完成 net8/net10、trimmed publish 和 NativeAOT 验收。

## 验收清单

### 功能

- 两种模式的建库、schema/table 存在判断、描述、增加 measurement/列和 TTL；
- 树模型按设备/变量分组，表模型按行批次，分别验证 1、100、10000 点 Tablet 写入；
- 空字段、布尔、整数、浮点、字符串、时间和 JSON；
- 树模型路径/时间范围/聚合，表模型标签/时间范围/聚合、排序、分页和空结果；
- 表模型自定义 SQL 的建表、插入、删除、分组、默认值、非法参数和分页字典结果；
- TDengine 自定义 SQL 的分组键、子表数量、子表稳定命名、超级表查询和跨分组分页；
- QuestDB 自定义 SQL 的分组行聚合、单表查询和合法清理语句；
- 断线、服务重启、连接池耗尽、取消和超时；
- 重试后批次可追踪，不出现静默丢失或无法解释的重复。

### 质量与性能

- 集成测试固定 IoTDB 2.0.8 服务，分别启动树模型和表模型场景，不使用模拟 `DbConnection` 代替真实协议；
- 测量每秒点数、批次延迟、P95/P99、内存峰值、GC、队列积压和失败重试；
- 运行 net8/net10 的裁剪发布和 NativeAOT 样例，记录 Thrift 依赖是否需要保留元数据；
- 验证插件卸载/重载、客户端复制和异步释放没有连接池泄漏。

## 最终完成门禁：真实数据库实测（必须）

当本方案涉及的全部功能完成后，**不得只凭单元测试、SQL 字符串断言、Mock、模拟 `DbConnection` 或本地假数据宣布完成**。必须连接真实的 IoTDB、TDengine 和 QuestDB 实例，完成三种后端的功能、异常、重连和性能实测，并保存测试结果、服务端版本、客户端版本、Docker 镜像标签/摘要和关键日志。

本机已有可用实例时可以直接使用；没有实例或 Docker 镜像时，测试脚本必须先检查并拉取官方镜像，再启动容器。建议使用以下固定验证基线，端口映射可按本机冲突情况调整：

```text
# IoTDB 2.0.8，树模型和表模型共用 RPC 端口
docker image inspect apache/iotdb:2.0.8-standalone
docker pull apache/iotdb:2.0.8-standalone       # inspect 不存在时执行
docker run -d --name torm-iotdb-208 -p 16667:6667 apache/iotdb:2.0.8-standalone

# TDengine TSDB Community 3.4.2.5
docker image inspect tdengine/tsdb:3.4.2.5
docker pull tdengine/tsdb:3.4.2.5              # inspect 不存在时执行
docker run -d --name torm-tdengine-3425 -p 16030:6030 -p 16041:6041 tdengine/tsdb:3.4.2.5

# QuestDB 10.0.1
docker image inspect questdb/questdb:10.0.1
docker pull questdb/questdb:10.0.1              # inspect 不存在时执行
docker run -d --name torm-questdb-1001 -p 19000:9000 -p 18812:8812 -p 19003:9003 questdb/questdb:10.0.1
```

对应测试连接地址为：IoTDB `127.0.0.1:16667`，TDengine Native `127.0.0.1:16030`（WebSocket `127.0.0.1:16041`），QuestDB REST `127.0.0.1:19000`；实际账号密码以容器初始化结果和当前官方镜像文档为准，不写死在测试代码或日志中。

实际执行时必须：

1. 等待容器健康和对应协议端口可用，不能以 `docker run` 返回成功代替数据库就绪；
2. IoTDB 分别实测树模型和表模型，以及表模型 `CustomSqlEnable`；
3. TDengine 分别实测默认每变量子表和自定义模式每分组子表，检查子表数量、稳定命名、超级表查询和时间删除限制；
4. QuestDB 实测现有 TORM `QuestDbClient` 的 REST SQL、自定义 SQL、`DROP PARTITION`/`TRUNCATE TABLE`/TTL 和可选 `DEDUP UPSERT KEYS`；不引入 QWP 作为本方案前置依赖；
5. 覆盖空值、类型映射、时间精度、分页、取消、超时、断线重连、重复提交和服务重启；
6. 记录吞吐、P95/P99、内存、GC、队列积压、失败批次和数据核对结果；
7. 任一数据库、模式或关键功能未完成真实实测，都不能把本方案标记为“已完成”。

### Web 浏览器端到端验收（必须）

真实数据库实测必须通过 Gateway Web 界面完成一次完整闭环，不能只在后台直接构造 writer 或调用内部 API：

1. 构建并发布待验收的 Gateway 插件包；
2. 启动 Gateway Runtime Web，在浏览器登录；
3. 进入插件管理页，上传/安装插件，启用插件并完成重载，确认插件版本和状态可见；
4. 进入历史数据存储配置页，分别创建 IoTDB、TDengine（Taos）和 QuestDB 目标；
5. IoTDB 分别配置 `Model=tree`、`Model=table`，并在表模型下打开 `CustomSqlEnable`；
6. TDengine 分别验证默认模式和 `CustomSqlEnable=true`，配置 `GroupMode`、时间窗口和自定义建表/插入/清理 SQL；
7. QuestDB 分别验证默认模式和 `CustomSqlEnable=true`，配置合法的建表、插入、清理 SQL；
8. 在浏览器触发目标初始化和真实变量采集/写入，确认目标状态、运行日志、写入计数和错误信息；
9. 通过历史数据查询、自定义 SQL 数据查询、分页和导出页面验证结果，并使用 Docker 数据库 CLI/SQL 做行数、时间范围、schema 和 TDengine 子表数量的交叉核对；
10. 重启插件或数据库容器后再次从浏览器触发写入和查询，验证连接恢复、批次重试、TDengine 分组子表名稳定以及 QuestDB/IoTDB 清理策略；
11. 保存浏览器关键页面截图、目标配置、插件日志、数据库核对 SQL/结果和性能数据，作为完成证据。

浏览器验收必须覆盖以下路由结果：

```text
IoTDB + tree  + CustomSqlEnable=false -> 树模型历史 writer
IoTDB + table + CustomSqlEnable=false -> 表模型历史 writer
IoTDB + table + CustomSqlEnable=true  -> 表模型自定义 SQL writer
TDengine + CustomSqlEnable=false       -> 每变量子表默认 writer
TDengine + CustomSqlEnable=true        -> 每分组子表自定义 SQL writer
QuestDB + CustomSqlEnable=false        -> 默认历史 writer
QuestDB + CustomSqlEnable=true         -> 自定义 SQL writer
```

任何模式没有完成“浏览器添加/启用插件 -> 浏览器配置 -> 浏览器触发写入 -> 浏览器查询/导出 -> 实例核对”的闭环，都不能宣称方案完成。

如果最终实测命令预计超过 3 小时，遵循仓库长测规则，由用户手动执行；Codex 不自动启动该长测，也不以未执行的长测作为完成证明。

当前已经进入代码实施阶段。文档中的“已完成”只能由当前工作区源码、对应测试和真实数据库结果共同证明；历史计划描述不自动等于实现完成。每轮实测结果统一回填到本文末尾的实施记录，避免把设计目标和已完成事实混写。

## 风险与最终建议

| 风险 | 等级 | 处理方式 |
|---|---|---|
| 把关系型 CRUD 语义套在 IoTDB 上 | 高 | 采用 Native API，公开有限能力 |
| ADO 参数化与两种 Native 模型不匹配 | 高 | 不直接使用 `Apache.IoTDB.Data`，自有传输边界 |
| 事务/重试导致重复或错误回滚预期 | 高 | 拒绝事务承诺，批次可观测，先不接可靠镜像 |
| C# 客户端与 Thrift/AOT | 中高 | 单独做裁剪和 NativeAOT 验收 |
| IoTDB 服务端版本差异 | 中高 | 固定 2.0.8 兼容矩阵，不做旧版回退 |
| 高基数 measurement、路径或表标签设计不当 | 中 | PoC 阶段用真实设备/变量规模压测 |
| 自定义 SQL 模板携带关系库语法或参数 | 高 | 表模型专用 writer 校验 IoTDB 语法并使用受控字面量渲染 |
| TDengine 分组键不稳定导致子表膨胀 | 高 | 分组键与时间窗口解耦，使用稳定哈希并从超级表查询 |

**最终建议：做一个支持 `Model=tree|table` 的 `TORM.IoTDB` Native API 扩展和 ThingsGateway 历史 writer，不要立即做完整 TORM Provider。** 树模型承接 TGRuntime 设备/变量层级，表模型承接行式历史/宽表需求；两者显式配置、独立 schema、独立 writer，同时保住 IoTDB 写入性能并避免伪事务和伪参数化。

## QuestDB / TDengine 原生客户端详细设计

> 方案日期：2026-08-30
> 评估范围：`TORM.IoTDB`、`TORM.QuestDb`、`TORM.TaosData`、ThingsGateway 历史数据 writer 及其直接调用方
> 实施状态：作为本主方案的组成部分实施，代码实施进行中
> 目标基线：QuestDB 8.2.x、TDengine 3.4.x、.NET 8 / .NET 10

### 1. 结论

QuestDB 和 TDengine 应改成与当前 `TORM.IoTDB` 相同的边界模式：

1. 不再注册成 TORM 关系型 `IDbProvider`；
2. 不再暴露 `OrmClient`、`IAdo`、`DbConnection`、`DbCommand`、`DbParameter` 或 `DbDataReader`；
3. 每个包提供独立的连接选项、客户端、schema、写入、查询、维护和结果模型；
4. 原生协议能力直接暴露，未支持的事务、参数化、Queryable、Savable、BulkMerge 不再用空实现或异常壳伪装；
5. ThingsGateway 在历史 writer 层统一三种时序后端，TORM 核心只保留真正的关系型数据库能力；
6. 不保留生产环境双路径、旧 API 包装器、过时别名或 ADO.NET 兼容层。

推荐最终边界：

```text
ThingsGateway 历史业务接口
├─ SqlHisDataForwardWriter ─────── TORM OrmClient（SQL Server/MySQL/SQLite/PostgreSQL）
├─ QuestDbHisDataForwardWriter ─── QuestDbClient（现有 REST SQL + 临时 CSV 文件导入）
├─ TDengineHisDataForwardWriter ── TdengineClient（Native/WebSocket + STMT/Schemaless）
└─ IoTdbHisDataForwardWriter ───── IoTdbClient（SessionPool/TableSessionPool）
```

不建议新增通用 `ITimeSeriesOrm`、`ITimeSeriesProvider` 或把三者重新包装成统一 ADO.NET。数据库差异应由各自客户端管理，业务共性留在 Gateway 的 writer、查询输入和返回 DTO 层。

### 2. 现状事实

#### 2.1 `TORM.IoTDB` 已形成正确边界

当前 `TORM.IoTDB` 已具备以下特征：

- `IoTdbClient` 根据显式 `Model=tree|table` 路由到独立客户端；
- 树模型使用 `SessionPool`，表模型使用 `TableSessionPool`；
- schema 使用独立的 `IoTdbDevice/IoTdbMeasurement` 和 `IoTdbTable/IoTdbColumn` 属性；
- 写入直接构造 Native API 的 `Tablet` / `RowRecord`；
- 查询返回 `IoTdbQueryResult`，没有实现 `DbDataReader`；
- Gateway writer 明确声明不暴露关系型 `OrmClient`；
- 没有把事务、Upsert、通用 Queryable 映射成不可靠的假实现。

主要证据：

- `src/TORM.IoTDB/IoTdbClient.cs`
- `src/TORM.IoTDB/IoTdbTreeClient.cs`
- `src/TORM.IoTDB/IoTdbTableClient.cs`
- `src/TORM.IoTDB/IoTdbTreeSchema.cs`
- `src/TORM.IoTDB/IoTdbTableSchema.cs`
- `src/TORM.IoTDB/IoTdbQueryResult.cs`
- `ThingsGatewayRuntime.Plugin/HisData/IoTDB/IoTdbHisDataForwardWriter.cs`

本方案复用的是这种“显式能力边界”，不是逐行复制 IoTDB 当前实现。

#### 2.2 QuestDB 已经是原生 REST 客户端，却仍被 Provider 外壳束缚

当前 QuestDB 实际能力来自 `QuestDbClient`：

- `/exec` 执行 SQL；
- `/imp` 导入 CSV；
- CodeFirst 通过 REST SQL 建表；
- BulkCopy 通过 CSV 导入。

但它仍被包装成 `IDbProvider`：

- `QuestDbProvider.CreateConnection` 和 `CreateParameter` 直接抛出不支持异常；
- Insertable、Updatable、Savable、Deletable 均不可用；
- `QuestDbHisDataForwardWriter` 却持有 `OrmClient` 并调用 `db.Ado.ExecuteReaderAsync`；
- `DatabaseType.QuestDb`、`EntityInfo` 和 `EntityColumnInfo` 因此被迫携带 QuestDB 专属字段；
- `TAdmin` 仅为 Provider 注册而引用 `TORM.QuestDb`。

这不是有限 Provider，而是原生客户端与关系型外壳同时存在，调用边界已经互相矛盾。

当前需要拆除的是 ADO.NET 和 OrmClient 外壳，不是 HTTP CSV 导入链路。以下行为作为本轮冻结契约保留：

- `QuestDbClient` 当前公开类型、方法签名和响应 DTO；
- `/exec` SQL 查询和执行；
- `/imp` multipart CSV 导入；
- 每批先生成临时 CSV 文件，再通过 `FileStream` 调用 `ImportCsvStreamAsync`；
- 上传完成或失败后在 `finally` 删除临时文件；
- `ConnectionStringBuilder` 当前公开属性和连接串格式。

临时文件是当前批量导入的内存稳定边界，不得替换成 `MemoryStream`、完整 CSV 字符串、完整 `byte[]`、Pipe、自定义生产流或 ILP。允许在不改变上述契约的前提下修复明确的安全或生命周期缺陷，但不重构 HTTP 客户端接口。

主要证据：

- `src/TORM.QuestDb/Ado/DbProvider/QuestDbProvider.cs`
- `src/TORM.QuestDb/QuestDb/Driver/QuestDbClient.cs`
- `src/TORM.QuestDb/BulkCopy/QuestDbBulkCopyProvider.cs`
- `src/TORM.QuestDb/CodeFirst/QuestDbCodeFirst.cs`
- `ThingsGatewayRuntime.Plugin/HisData/QuestDbHisDataForwardWriter.cs`

#### 2.3 TDengine 已有原生/WebSocket 驱动，却被 ADO.NET 二次包装

当前 `TORM.TaosData` 底层已经有：

- `NativeClient`：直接调用 TDengine C API；
- `WSClient`：WebSocket、重连、地址发现和 HA；
- `IRows` / `BlockReader`：直接读取 Native/WS 原始 block；
- Schemaless 写入；
- TMQ Native / WebSocket consumer。

ADO.NET 层额外增加了：

- `TaosDataOrmClient : OrmClient`；
- `TaosDataAdo : IAdo`；
- `TDengineConnection : DbConnection`；
- `TDengineCommand : DbCommand`；
- `TDengineDataReader : DbDataReader`；
- `TDengineParameter` 和参数集合。

这些包装没有提供完整 ADO 语义：

- `Transaction` 始终为 `null`，Begin/Commit/Rollback 是空任务；
- `TDengineCommand` 查询时没有消费参数集合，参数化只是外观；
- `Cancel()` 不支持，`CommandTimeout` 没有贯穿到底层请求；
- 底层 `ITDengineClient` 只有同步 `Query/Exec`，ADO 的异步方法不能提供真正的异步与请求级取消；
- `TDengineDataReader.IsClosed` 固定返回 `false`；
- `TaosDataOrmClient` 两个公开构造器构造后立即抛异常；
- Gateway writer 大量向下转换为 `TaosDataAdo`，说明 `OrmClient` 并没有形成有效抽象。

主要证据：

- `src/TORM.TaosData/TaosData/TaosDataOrmClient.cs`
- `src/TORM.TaosData/TaosData/TaosDataAdo.cs`
- `src/TORM.TaosData/TaosData/Core/TDengineConnection.cs`
- `src/TORM.TaosData/TaosData/Core/TDengineCommand.cs`
- `src/TORM.TaosData/TaosData/Core/TDengineDataReader.cs`
- `src/TORM.TaosData/TaosData/Driver/ITDengineClient.cs`
- `ThingsGatewayRuntime.Plugin/HisData/TDengineHisDataForwardWriter.cs`

### 3. 目标设计原则

#### 3.1 只承诺数据库真实支持的能力

- 不提供伪事务；
- 不提供只收集但不绑定的伪参数；
- 不把同步 Native API 包装成 `Task.Run` 异步；
- 不为统一接口返回空对象或在调用深处才抛 `NotSupportedException`；
- 不把 CSV 导入、STMT、Schemaless、TMQ、TTL、stable/subtable 等能力压扁成关系型 CRUD。

#### 3.2 配置必须显式且唯一

- 每个包只有一种当前版本连接串格式；
- 不接受 `Host/Server`、`User/Uid` 等多别名；
- 非法端口、协议、TLS、超时、数据库名必须在创建客户端前失败；
- `ToString()` 和日志只输出脱敏配置；
- 协议选择不自动探测、不失败回退。

#### 3.3 查询同时提供流式和物化入口

- 大结果使用 `IAsyncEnumerable<T>` 或数据库原生 row reader；
- 小结果/元数据查询允许 `QueryResult` 物化；
- 列元数据只创建一次并由所有行共享；
- 流式行不为每行创建大小写不敏感字典；
- 第一行可消费前不得等待完整响应物化。

#### 3.4 写入优先使用数据库原生批量协议

- QuestDB：保持现有 REST `/exec` 和 `/imp`；运行态写入继续使用“临时 CSV 文件 + FileStream + `ImportCsvStreamAsync`”；只移除外层 ORM BulkCopy/ADO 依赖；
- TDengine：STMT/Schemaless/原生批量块是写入主路径；禁止每批构造巨型多表 INSERT 字符串；
- schema、列顺序、类型转换和写入计划按类型/目标缓存；
- 不在每批重复反射、重复生成 schema、重复创建连接客户端。

#### 3.5 不建立新的跨数据库伪抽象

不新增统一 Provider。可以共享的只有已出现真实重复的低层原语，例如：

- 安全标识符校验模式；
- UTC 时间转换规则；
- Gateway 层的历史查询条件 AST；
- Gateway 层的分页、序列查询和返回 DTO。

QuestDB row、TDengine block、IoTDB SessionDataSet 的生命周期不同，不应共享同一个 reader 基类。

### 4. QuestDB 目标架构

#### 4.1 建议目录

```text
src/TORM.QuestDb/
├─ QuestDb/Driver/
│  ├─ ConnectionStringBuilder.cs       # 保留当前公开接口
│  ├─ QuestDbClient.cs                 # 保留当前 HttpClient 接口、响应 DTO、/exec 和 /imp
│  └─ QuestDbJsonSerializerContext.cs
├─ Write/
│  └─ QuestDbCsvBulkWriter.cs          # 脱离 IBulkCopy，但保留临时文件 CSV 算法
├─ Schema/
│  ├─ QuestDbTableClient.cs
│  ├─ QuestDbTableDefinition.cs
│  ├─ QuestDbSchema.cs
│  └─ QuestDbValueConverter.cs
├─ Attributes/
│  ├─ QuestDbTableAttribute.cs
│  └─ QuestDbColumnAttribute.cs
├─ QuestDbIdentifier.cs
└─ QuestDbSqlLiteralEncoder.cs
```

不新增 `QuestDbRestTransport`、`QuestDbHttpClientFactory`、`QuestDbWriteClient` 或 ILP transport。现有 `QuestDbClient` 继续拥有 HttpClient 和 HTTP 请求生命周期。

#### 4.2 公开客户端

```csharp
public sealed class QuestDbClient : IDisposable
{
    public QuestDbClient(ConnectionStringBuilder builder);

    public Task<QueryResponse> QueryAsync(string sql, CancellationToken cancellationToken = default);
    public Task<long> ExecuteAsync(string sql, CancellationToken cancellationToken = default);
    public Task<ImpResponse> ImportCsvStreamAsync(
        Stream csvStream,
        string tableName,
        string? schema = null,
        string? timestampColumn = null,
        CancellationToken cancellationToken = default);
    public bool IsAvailable();
    public void Dispose();
}
```

以上公开签名、`QueryResponse`、`ImpResponse`、`SchemaItem`、`QuestDbException`、REST 路径及 multipart 字段均保持现状。Gateway 和新的 CSV writer 直接使用该客户端，不再通过 `OrmClient.Ado` 间接调用。

#### 4.3 连接配置

保持当前 `ConnectionStringBuilder` 公开属性和连接串格式：

```text
Host=127.0.0.1;
Port=9000;
Database=;
Username=admin;
Password=secret;
UseSSL=false;
ConnectTimeout=30;
ReadTimeout=60;
```

本轮不重命名连接键、不引入 ILP endpoint、不改变 `GetBaseUrl()` 规则。配置校验和证书行为如需修复，应作为独立问题评估，不能夹带在去 ADO.NET 改造中改变公共接口。

#### 4.4 schema 模型

QuestDB 自己维护映射，不再使用 TORM `EntityInfo`：

```csharp
[QuestDbTable("history_number", PartitionBy = QuestDbPartitionBy.Day, Ttl = "30d", Wal = true)]
public sealed class QuestHistoryNumberRow
{
    [QuestDbColumn("collect_time", Kind = QuestDbColumnKind.Timestamp)]
    public DateTime CollectTime { get; set; }

    [QuestDbColumn("variable_id", Kind = QuestDbColumnKind.Symbol)]
    public long VariableId { get; set; }

    [QuestDbColumn("value", Kind = QuestDbColumnKind.Field)]
    public double Value { get; set; }
}
```

固定约束：

- 每个表恰好一个 designated timestamp；
- Symbol 只用于低基数字段；
- TTL、WAL、PARTITION、O3、DEDUP 是 QuestDB 表定义，不进入 TORM 通用实体元数据；
- schema 在首次使用时构建并缓存；
- 运行态写入计划可以缓存列访问器和 CSV schema，但不得改变 CSV 文件生成与上传链路。

#### 4.5 写入

运行态主路径保持当前实现：

```text
IEnumerable<T>
  → Chunk(BatchSize)
  → Path.GetTempFileName()
  → StreamWriter 逐行生成 CSV
  → FileStream(FileOptions.SequentialScan)
  → QuestDbClient.ImportCsvStreamAsync(...)
  → 校验 rowsImported / rowsRejected
  → finally 删除临时文件
```

实施规则：

1. 临时文件方案是固定实现，不列为待优化项；
2. 禁止改成 `MemoryStream`、完整 CSV 字符串、完整 `byte[]`、Pipe 或自定义生产流；
3. 禁止引入 ILP 替换 `/imp`；
4. 保持 `BatchSize` 分批，单次只生成一个临时文件；
5. 保持 `FileOptions.SequentialScan` 和小缓冲写入；
6. 上传完成或失败后必须在 `finally` 删除当前临时文件；
7. 保持 schema JSON、timestamp column、CSV 转义和 UTC 时间格式；
8. 保持 `rowsImported/rowsRejected` 校验和 Int32 溢出检查；
9. 新的 `QuestDbCsvBulkWriter<T>` 只负责从 `IBulkCopy<T>`/`IAdo` 解耦，不改变上述算法。

#### 4.6 查询

保持当前查询和执行入口：

```csharp
Task<QueryResponse> QueryAsync(string sql, CancellationToken cancellationToken = default);
Task<long> ExecuteAsync(string sql, CancellationToken cancellationToken = default);
```

规则：

- `QueryAsync` 继续返回现有 `QueryResponse`；
- 不新增 `QueryRowsAsync`、row reader 或流式 JSON 公共接口；
- Gateway 从 `Columns` 和 `Dataset` 映射业务 DTO；
- 原始 SQL 入口明确表示调用方拥有 SQL；动态业务条件通过 Gateway 的 QuestDB renderer 生成；
- 不提供 `DbParameter`，也不伪装 REST `/exec` 支持服务器参数绑定。

#### 4.7 表维护

表维护代码可以从 `ICodeFirst` 中解耦，但继续复用现有 `QuestDbClient.ExecuteAsync/QueryAsync`：

- `EnsureTableAsync<T>`；
- `TableExistsAsync`；
- TTL、WAL、O3 和 partition 定义校验；
- `TruncateAsync`、显式 partition 清理；
- schema 对比只覆盖 QuestDB 确认支持的变更。

不再实现 TORM `ICodeFirst`，因为后者承诺了跨关系库的表、列、索引和数据库维护形态。

### 5. TDengine 目标架构

#### 5.1 建议目录

```text
src/TORM.TaosData/
├─ TdengineClient.cs
├─ TdengineProtocol.cs
├─ TdengineConnectionOptions.cs
├─ TdengineConnectionStringBuilder.cs
├─ TdengineException.cs
├─ TdengineIdentifier.cs
├─ TdengineSqlLiteralEncoder.cs
├─ Query/
│  ├─ TdengineQueryClient.cs
│  ├─ TdengineQueryResult.cs
│  ├─ TdengineColumn.cs
│  └─ TdengineRowReader.cs
├─ Write/
│  ├─ TdengineWriteClient.cs
│  ├─ TdengineInsertBatch.cs
│  ├─ TdengineSchemalessBatch.cs
│  └─ TdengineWriteResult.cs
├─ Schema/
│  ├─ TdengineSchemaClient.cs
│  ├─ TdengineDatabaseDefinition.cs
│  ├─ TdengineStableDefinition.cs
│  └─ TdengineChildTableDefinition.cs
├─ Transport/
│  ├─ ITdengineTransport.cs
│  ├─ NativeTdengineTransport.cs
│  └─ WebSocketTdengineTransport.cs
├─ Blocks/
│  ├─ BlockReader.cs
│  └─ BlockWriter.cs
└─ TMQ/
   ├─ Native/
   └─ WebSocket/
```

当前 `Driver/Impl`、block reader/writer、HA 和 TMQ 代码可以迁移保留；ADO.NET `Core` 目录不保留。

#### 5.2 协议必须显式

```csharp
public enum TdengineProtocol
{
    Native,
    WebSocket
}
```

- 一个客户端只绑定一个协议；
- Native 不自动切 WebSocket；
- WebSocket 失败不自动切 Native；
- HA 只在同一协议地址集合内工作；
- 连接诊断输出当前协议和目标节点。

#### 5.3 同步与异步语义

两种 transport 不应假装相同：

- WebSocket transport 实现真正的异步发送、响应和 block fetch，支持 request id、超时和取消；
- Native transport 优先使用 TDengine 原生异步/取消 API；
- 若目标 Native API 无法可靠取消，则公开同步 `Execute/Query`，Gateway 在自身后台写入线程调用；
- 禁止驱动内部 `Task.Run`；
- 禁止把同步 `DbCommand.ExecuteNonQuery` 包成看似可取消的 `ExecuteNonQueryAsync`。

统一 facade 可以暴露 transport capability：

```csharp
public sealed record TdengineCapabilities(
    bool SupportsTrueAsync,
    bool SupportsRequestCancellation,
    bool SupportsStmt,
    bool SupportsSchemaless,
    bool SupportsTmq);
```

#### 5.4 查询结果

现有 `IRows` / `AbstractRows` 比 `DbDataReader` 更接近真实协议，应演进为 `TdengineRowReader`：

- 直接拥有 Native result pointer 或 WebSocket result id；
- 共享一次列元数据和 ordinal map；
- Native 支持同步 `Read()`；
- WebSocket 支持 `ReadAsync()`；
- Dispose/DisposeAsync 必须释放 result；
- `IsClosed`、Completed 和当前 block 生命周期使用真实状态；
- 不创建 `DataTable` schema；
- 不继承 `DbDataReader`；
- 不支持多结果集时不暴露对应 API。

便利层可提供：

```csharp
Task<TdengineQueryResult> QueryMaterializedAsync(...);
TdengineRowReader Query(...);                    // Native
IAsyncEnumerable<TdengineRow> QueryAsync(...);  // WebSocket
```

#### 5.5 schema 与 stable/subtable

`TdengineSchemaClient` 直接表达 TDengine 模型：

```csharp
await client.Schema.EnsureDatabaseAsync(databaseDefinition, cancellationToken);
await client.Schema.EnsureStableAsync(stableDefinition, cancellationToken);
await client.Schema.EnsureChildTableAsync(childTableDefinition, cancellationToken);
await client.Schema.SetRetentionAsync(stableName, saveDays, cancellationToken);
```

固定约束：

- stable 必须有时间主列；
- TAG 和普通列分开建模；
- 子表名由稳定 ID 生成，不使用可变显示名称；
- KEEP/TTL 是 TDengine schema 能力，不映射 TORM 分表；
- 不映射 `OrmIndex`、identity、关系型主键或事务。

#### 5.6 写入

Gateway 历史主路径应替换当前巨型 SQL 拼接：

1. 初始化时缓存 string/number stable 定义；
2. 按 variable id 或分组 ID 解析稳定 child table；
3. 优先使用 STMT 批量绑定；
4. 对适合的场景使用 Schemaless line/telnet/json；
5. 同一批数据只分组一次，避免对 `IEnumerable` 做两次 `Where`；
6. 不把每个值转成 `JsonElement` 后再转回字符串；
7. 批次结果返回提交数量和 request id；
8. block/buffer 所有权不得越过未完成的异步请求；
9. TMQ 保持独立 consumer API，不通过查询客户端或 ADO.NET 暴露。

公开入口示例：

```csharp
ValueTask<TdengineWriteResult> InsertAsync(
    TdengineInsertBatch batch,
    CancellationToken cancellationToken = default);

ValueTask<TdengineWriteResult> SchemalessInsertAsync(
    TdengineSchemalessBatch batch,
    CancellationToken cancellationToken = default);
```

#### 5.7 参数与动态 SQL

移除 `TDengineParameter` 后按能力区分：

- 写入使用 STMT 的真实绑定；
- 查询若 transport 支持真实 prepared statement，则使用其参数类型；
- 不支持服务器绑定的 SQL 使用 `TdengineSqlLiteralEncoder` 编码值；
- 表名、stable 名、列名必须经过白名单/标识符校验；
- Gateway 的 ConditionalModel 先转换为 provider-neutral filter AST，再由 TDengine renderer 生成 SQL；
- 不继续传递 `@variableId` 但不替换参数的现状。

### 6. TORM 核心清理

QuestDB 脱离 Provider 后，TORM 核心只保留关系型类型：

#### 6.1 删除的核心耦合

- 从 `DatabaseType` 删除 `QuestDb`；
- 从 `DbProviderFactory` / ModuleInitializer generator 删除 QuestDB 注册；
- 从 TORM 核心移出 `QuestDbTableAttribute`、`QuestDbColumnAttribute`、`QuestDbPartitionBy`；
- 从 `EntityInfo` 删除 QuestDB partition、TTL、WAL、symbol、O3 字段；
- 从 `EntityColumnInfo` 删除 QuestDB symbol、timestamp、cache 字段；
- 从 TORM 核心 README 的关系型驱动列表中移除 QuestDB Provider 表述。

这些类型迁入 `TORM.QuestDb` 自己的 namespace，由 `QuestDbSchema` 解析。

#### 6.2 QuestDB 包删除/替换清单

删除：

- `Ado/DbProvider/QuestDbProvider.cs`
- `DbBind/QuestDbDbBind.cs`
- `BulkCopy/QuestDbBulkCopyProvider.cs`
- `CodeFirst/QuestDbCodeFirst.cs`

保留：

- `QuestDb/Driver/ConnectionStringBuilder.cs` 的当前公开接口和连接串；
- `QuestDb/Driver/QuestDbClient.cs` 的当前 HttpClient、方法签名、响应 DTO、`/exec` 和 `/imp`；
- 当前按批次生成临时 CSV 文件、打开 `FileStream` 上传并在 finally 删除的算法；
- 当前 `QueryResponse` 物化查询结果。

替换：

- `QuestDbBulkCopyProvider<T> : BulkCopyProvider<T>` -> 不依赖 `IAdo` 的 `QuestDbCsvBulkWriter<T>`；
- `QuestDbCodeFirst : ICodeFirst` -> 直接调用现有 `QuestDbClient` 的表维护类。

#### 6.3 TDengine 包删除/替换清单

删除：

- `TaosDataOrmClient.cs`
- `TaosDataAdo.cs`
- `Core/TDengineConnection.cs`
- `Core/TDengineCommand.cs`
- `Core/TDengineDataReader.cs`
- `Core/TDengineParameterCollection.cs`
- `Core/TdengineParameter.cs`
- `Core/TDengineFactory.cs`
- `Core/TDengineConnectionStringBuilder.cs`

保留并重构：

- Native/WebSocket transport；
- block reader/writer；
- request id、错误码、HA、地址发现；
- Schemaless；
- TMQ Native/WebSocket consumer；
- 类型、时间精度和时区转换。

#### 6.4 项目依赖

- 两个包不得使用 TORM `OrmClient/IAdo/IDbProvider` 等关系型运行时类型；
- `TORM.QuestDb` 没有公共工具需求时移除 TORM 核心项目引用；
- `TORM.TaosData` 若仍复用 TORM/TUtility 的非 ORM 工具，可以保留项目引用，但生产客户端不得因此回到 ORM/ADO 路径；
- `TAdmin` 移除仅为 QuestDB Provider 注册存在的包引用；
- ThingsGateway Plugin 直接引用两个原生客户端包；
- ThingsGateway Application 不再通过通用 `HisDataLog` 承载 QuestDB 属性。

### 7. ThingsGateway 迁移方案

#### 7.1 writer 基类去除强制 OrmClient

当前 `HisDataForwardWriterBase` 的默认查询和变量信息初始化依赖 `GetOrmClient()`，导致 IoTDB 只能提供一个抛异常的实现。

推荐直接调整当前契约：

```text
HisDataForwardWriterBase
├─ 只保留历史业务方法：初始化、写入、分页查询、序列查询、清理、释放
├─ 不再声明 GetOrmClient()
└─ 关系型默认查询只能在显式 capability 存在时执行

IRelationalHisDataForwardWriter
└─ GetOrmClient()  // 仅 SQL writer / relational mirror 实现
```

迁移规则：

- `SqlHisDataForwardWriter` 承接当前基类里的关系型默认查询；
- `CustomSqlHisDataForwardWriter` 若仅支持关系库，继续实现 relational capability；
- QuestDB、TDengine、IoTDB writer 不实现 relational capability；
- `DataRecordForwardTargets` 使用 capability 判断初始化、变量信息表和可靠历史；
- 时序 writer 不再通过 `GetOrmClient => throw` 表示“不支持”。

可靠历史、镜像和变量信息表当前只支持四种关系型数据库，该边界保持不变。

#### 7.2 QuestDB writer

替换内容：

- `_db: OrmClient` -> `_client: QuestDbClient`；
- `_bulkCopyString/_bulkCopyNumber` -> 缓存的 `QuestDbCsvBulkWriter<T>`；
- `QuestDbCodeFirst` -> `QuestDbTableClient`；
- `DbDataReader` -> `QuestDbRow`；
- `db.Ado.CreateParameter` -> QuestDB 查询 renderer / literal encoder；
- `BigTextScriptHistoryTable.GetDynamicSQLBase` -> QuestDB 专用模板执行器；
- `DatabaseUtil.GetDb(DatabaseType.QuestDb)` -> 直接构造 QuestDb options/client。

默认写入继续使用临时 CSV 文件和 REST `/imp`；查询、DDL、COUNT、聚合和 TTL 继续使用现有 REST `/exec`。

#### 7.3 TDengine writer

替换内容：

- `_db: TaosDataOrmClient` -> `_client: TdengineClient`；
- 删除所有 `(TaosDataAdo)db.Ado` 转换；
- `DbDataReader` -> `TdengineRowReader`；
- `DbParameter[]` -> STMT 参数或受控 literal renderer；
- 保留当前“stable + 每变量子表 + 多表 INSERT”的用户层写入语义，但直接由 `TdengineClient` 执行；Schemaless 作为显式独立入口，不暗中替换默认模式；
- `TaosDataOrmClientUtil` 删除，日志通过客户端诊断回调或 `ILogger` 注入；
- 连接测试直接调用 `TdengineClient.CheckHealth`；
- 自定义 SQL 使用 TDengine 专用模板执行器，不再走 DynamicSQLBase + OrmClient。

#### 7.4 自定义 SQL

三种时序 writer 都使用同一个 Gateway 业务模板模型，但由各自 renderer 执行：

```text
HisDataCustomTemplateConfig
        │
        ▼
HistoryTemplateCompiler（检查允许的占位符）
        ├─ QuestDbTemplateRenderer
        ├─ TdengineTemplateRenderer
        └─ IoTdbTableTemplateRenderer
```

固定占位符由编译器识别；标识符与值分开处理。禁止简单字符串替换使值进入表名或 SQL 结构位置。

#### 7.5 配置枚举

- Gateway 的 `HisDataDatabaseType.QuestDb/TDengine/IoTDB` 保留；
- 它们不再转换为 TORM `DatabaseType`；
- `ToTormDatabaseType` 只接受四种关系型值；
- 连接测试 switch 直接调用对应原生客户端。

### 8. 能力矩阵

| 能力 | QuestDB 原生客户端 | TDengine 原生客户端 | IoTDB 当前客户端 | TORM 关系型 |
|---|---|---|---|---|
| 连接 | 现有 HttpClient REST | Native / WebSocket | SessionPool / TableSessionPool | DbConnection |
| schema | Quest table definition | database/stable/subtable | tree/table schema | CodeFirst |
| 批量写入 | 临时 CSV 文件 + `/imp` | STMT / Schemaless | Tablet / Record | BulkCopy/Insertable |
| 查询 | REST SQL row stream | Native/WS block reader | SessionDataSet | DbDataReader |
| 参数 | 无伪参数；受控 SQL/协议绑定 | STMT 或受控 SQL | Native API / 受控 SQL | DbParameter |
| 事务 | 不暴露 | 不暴露 | 不暴露 | 支持 |
| Queryable | 不暴露 | 不暴露 | 不暴露 | 支持 |
| Savable/Upsert | 显式 DEDUP 配置，不映射 Savable | 不映射 | 不映射 | 支持 |
| 分表 | partition/TTL | stable/subtable/KEEP | 原生分区/TTL | TORM SplitTable |
| 消费订阅 | 无 | TMQ | 无 | 无 |

### 9. 失败语义与可靠性

#### 9.1 写入结果

两种客户端统一在各自 namespace 内提供同形但不共享基类的结果：

```csharp
public sealed record WriteResult(
    int Submitted,
    int Accepted,
    int Rejected,
    string? RequestId,
    WriteCommitState CommitState);
```

`CommitState` 至少区分：

- `Committed`：服务端确认；
- `Rejected`：服务端明确拒绝；
- `Unknown`：连接中断，无法确认是否提交。

Gateway 只有在 `Committed` 后确认 CacheDB 出站记录。`Unknown` 是否重试由目标的去重能力和可靠策略决定，不能把网络异常简单等同于“未写入”。

#### 9.2 异常

每个包定义自己的异常层次：

- 连接/认证；
- 配置；
- schema；
- 查询；
- 写入拒绝；
- 超时/取消；
- 提交状态未知。

异常不得携带密码、token、完整认证头或未限制长度的服务端响应。

### 10. 性能目标

#### 10.1 QuestDB

- 保持 `BatchSize` 分批和单批单临时文件，禁止完整 CSV 进入托管内存；
- 保持 `StreamWriter` 小缓冲、`FileStream` 顺序读取和 multipart `/imp`；
- 临时文件上传结束或失败后必须删除，不允许残留；
- schema/反射只在计划创建时执行；
- 不新增内存流、Pipe、生产流、ILP 或并行生成多个批次文件；
- 连接和 `HttpClient` 生命周期保持现有 `QuestDbClient` 语义；
- 去除 ADO 外壳后，同负载吞吐、P95 延迟和托管内存不得低于当前临时 CSV 文件基线。

#### 10.2 TDengine

- 删除 DbConnection/DbCommand/DbDataReader/DbParameter 每请求分配；
- 默认 writer 先保持现有多子表 SQL 的表结构与批次语义；只有在同负载基准和用户层回归完成后，才单独切换 STMT/Schemaless；
- Native block 直接读取，不复制为中间 `object[][]`；
- WebSocket block 在 reader 生命周期结束前持有，结束后立即释放 result；
- 不使用 `Task.Run` 模拟异步；
- 同负载下吞吐不得低于现有 Native/WS 直接客户端基线，P95 延迟不得回退超过 5%。

#### 10.3 基准负载

至少固定以下矩阵：

- 写入批次：100、1,000、10,000、100,000 行；
- 列数：5、20、100；
- 字符串长度：16、256、4,096；
- 查询结果：1,000、100,000、1,000,000 行；
- TDengine 子表数：10、1,000、10,000；
- 并发 writer：1、4、16；
- Native/WebSocket 分别测量；
- 记录吞吐、P50/P95/P99、累计分配、峰值存活内存、GC 次数和连接数。

修改前后必须使用同一服务端版本、同一容器资源和同一数据集重新采样。

### 11. 测试方案

#### 11.1 单元测试

QuestDB：

- 连接串唯一键、非法值、脱敏；
- identifier 和 literal 编码；
- schema 类型、timestamp、symbol、TTL、WAL、DEDUP；
- 临时 CSV 文件各 CLR 类型、null、特殊浮点、UTC、转义和 schema；
- 每批只产生一个临时文件，成功、拒绝、取消和异常路径均删除文件；
- JSON 流式结果的列、空值、错误响应和截断；
- 写入 `Committed/Rejected/Unknown`。

TDengine：

- Native/WebSocket options；
- database/stable/subtable SQL；
- TAG、时间精度、无符号边界、decimal 和 JSON；
- block reader 的类型、null、边界、截断和释放；
- STMT/Schemaless batch；
- request id、取消、超时、重连和 HA 地址切换；
- TMQ poll/commit/seek/close 生命周期。

#### 11.2 Docker 集成测试

扩展当前 `test/TORM.Test/docker-compose.yml`：

- QuestDB 保持当前 REST `/exec` 和 `/imp` 端口；
- 新增 TDengine 单节点服务，分别开放 Native 和 taosAdapter WebSocket；
- 健康检查必须验证真实查询，不只验证 TCP 端口；
- 每个测试创建唯一数据库/表并在 finally 清理；
- Native、WebSocket、QuestDB REST CSV、REST SQL、TMQ 分组执行并独立报告。

#### 11.3 Gateway 回归

每个时序 writer 至少覆盖：

- 连接测试；
- 初始化 schema；
- 字符串/数值/布尔写入；
- UTC 与未指定 DateTime；
- 分页查询；
- 时间范围和变量 ID 查询；
- 聚合序列；
- 自定义 SQL；
- TTL/KEEP 清理；
- 取消、释放和后台任务关闭；
- CacheDB 成功确认与提交状态未知；
- QueryOnly 模式；
- 不支持 relational capability 时不调用 `GetOrmClient`。

#### 11.4 发布门槛

- 两个包不得实现或生产使用 `DbConnection/DbCommand/DbDataReader/DbParameter`；仅连接串解析器继承 `DbConnectionStringBuilder` 不等于暴露 ADO 数据访问能力；
- 两个包均不得引用 TORM `OrmClient/IAdo/IDbProvider`；
- 全仓库搜索不存在旧 ADO 类型调用；
- QuestDB/TDengine Docker 集成全部通过；
- Gateway 对应 writer 全部通过；
- TORM 四种关系型数据库完整测试通过；
- net8/net10 build、trim 分析和 AOT smoke test 通过；
- 同负载性能复测达到第 10 节门槛。

### 12. 实施阶段

#### P0：冻结契约和基线

1. 记录现有 QuestDB/TDengine 所有生产调用点；
2. 固定服务端和 Docker 版本；
3. 建立当前写入/查询性能基线；
4. 固化 Gateway 查询、写入、TTL、自定义 SQL 行为测试；
5. 确认 Native/WebSocket/TMQ 的发布平台矩阵。

完成标准：没有代码替换前，现有功能和性能可以重复测量。

#### P1：QuestDB 独立客户端

1. 冻结现有 `ConnectionStringBuilder`、`QuestDbClient`、响应 DTO、`/exec` 和 `/imp` 接口；
2. 实现独立 schema 和表维护类，内部继续调用现有 `QuestDbClient`；
3. 将现有临时 CSV 文件 BulkCopy 算法迁入不依赖 IAdo 的 `QuestDbCsvBulkWriter<T>`；
4. 重写 QuestDB Gateway writer，直接持有现有 `QuestDbClient` 和 CSV writer；
5. 迁移 QuestDB 测试，并增加临时文件清理与托管内存基线；
6. 删除 Provider、DbBind、ICodeFirst、IBulkCopy 旧入口；
7. 清理 TORM 核心 QuestDB 字段和枚举。

完成标准：Gateway QuestDB 不再创建 `OrmClient`，生产路径仍使用当前临时 CSV 文件 + `/imp`，且不存在 ADO 类型。

#### P2：TDengine 独立客户端

1. 将现有 Native/WS 驱动收口为 transport；
2. 实现强类型 options、query row reader 和 schema client；
3. 实现结构化 Schemaless write result；STMT 在 transport 能力完整暴露且真实基准通过后再作为显式写入模式；
4. 重写 TDengine Gateway writer 和连接测试；
5. 保留并整理 TMQ；
6. 删除 TaosDataOrmClient、TaosDataAdo 和全部 ADO Core 类型。

完成标准：Gateway TDengine 不再向下转换 IAdo，参数、取消和 reader 生命周期均由真实协议实现。

#### P3：Gateway writer 契约清理

1. 从 `HisDataForwardWriterBase` 移除强制 `GetOrmClient`；
2. 将关系型默认查询移动到 SQL writer；
3. 引入 relational capability，仅四种关系库实现；
4. 将自定义 SQL 编译为 provider-neutral template + provider renderer；
5. 更新目标初始化、变量信息表和可靠历史判断。

完成标准：IoTDB、QuestDB、TDengine writer 均没有抛异常的关系型占位成员。

#### P4：性能和发布验收

1. 运行全量 Docker 集成；
2. 运行 Gateway writer 回归；
3. 执行同负载性能复测；
4. 扫描依赖、公开 API、注释和文档；
5. 更新 NuGet 描述和迁移说明。

### 13. 风险与处理

| 风险 | 影响 | 处理 |
|---|---|---|
| QuestDB `/imp` 上传中断导致提交状态未知 | 重试可能重复 | 保留原始响应和批次诊断，不把网络异常假定为未写入 |
| QuestDB REST 大结果仍全量 JSON | 高内存和高首行延迟 | 保持现有接口，通过查询分页、结果上限和 Gateway 查询约束控制规模 |
| TDengine Native API 无可靠取消 | 取消语义虚假 | 暴露同步能力；Gateway 后台线程调用，不在驱动 Task.Run |
| WebSocket 重连时旧 result 仍存活 | 结果泄漏或读错连接 | result 绑定 connection lease，释放后才能归还/切换 |
| STMT 与动态表 schema 不一致 | 批量写入失败 | 初始化时缓存并校验 stable/child table write plan |
| 移出 EntityInfo 后属性映射变化 | schema 漂移 | 独立 schema 黄金 SQL 和真实库测试 |
| Gateway 基类仍默认调用 OrmClient | 运行时异常 | P3 契约清理作为发布阻断项 |
| TLS/认证日志泄密 | 安全问题 | 系统证书校验、可选 pin、统一脱敏 |
| Native 库平台差异 | Windows/Linux 发布失败 | 固定 RID 矩阵和启动 smoke test |

### 14. 明确不做

- 不实现 QuestDB/TDengine 的 TORM Queryable；
- 不实现 ADO.NET 兼容包；
- 不保留 `QuestDbProvider` 或 `TaosDataOrmClient` 转发壳；
- 不修改 QuestDB 当前 `QuestDbClient`、`ConnectionStringBuilder`、响应 DTO、`/exec` 或 `/imp` 公共契约；
- 不替换 QuestDB 当前临时 CSV 文件 + `FileStream` 上传实现；
- 不为 QuestDB 引入 MemoryStream、Pipe、自定义生产流或 ILP；
- 不提供伪事务；
- 不把 REST SQL 参数伪装成 `DbParameter`；
- 不用 `Task.Run` 包装 Native 同步调用；
- 不在生产环境双写旧路径和新路径；
- 不自动探测协议或失败回退；
- 不建立新的跨三库通用 ORM；
- 不在本轮改造 IoTDB 现有实现，IoTDB 仅作为边界设计参考。

### 15. 最终验收结论

完成本方案后：

- TORM 核心只服务真正的关系型 ORM；
- QuestDB 包保留当前 HttpClient REST SQL + 临时 CSV 文件导入接口，仅移除 ADO.NET 外壳；
- TDengine 包成为 Native/WebSocket/Schemaless/TMQ 的独立时序客户端，并明确报告当前 STMT capability；
- 三种时序库都通过显式客户端接入 Gateway，不再冒充 ADO.NET；
- Gateway 仍通过统一历史 writer 业务契约提供配置、写入、查询和清理能力；
- QuestDB 继续用临时文件隔离完整 CSV 的托管内存占用；本轮性能收益只来自移除无效 ADO 包装和重复对象。

## 2026-08-30 实施与实测记录

### 已完成代码边界

- `TORM.IoTDB` 已实现显式 Tree/Table 双模型、独立 attributes/schema、Record/Tablet、查询结果、连接池和受控释放；
- `TORM.QuestDb` 已实现独立 attributes/schema、`QuestDbTableClient`、`QuestDbCsvBulkWriter<T>`、提交状态和拒绝行/溢出处理；
- QuestDB 的 Provider、DbBind、旧 CodeFirst、旧 IBulkCopy 和 TORM 核心专有元数据已经删除；
- `TORM.TaosData` 已实现显式 Native/WebSocket options、`TdengineClient`、`TdengineRowReader`、`TdengineSchemaClient`、SQL literal renderer 和 Schemaless write result；
- TaosDataOrmClient、TaosDataAdo、DbConnection/DbCommand/DbDataReader/DbParameter Core 外壳已经删除；
- Gateway QuestDB、TDengine、IoTDB writer 均直接使用原生客户端，不实现 `IRelationalHisDataForwardWriter`；
- QuestDB 和 TDengine 的 `CustomSqlEnable` 使用共享受控模板分组器和各库原生 renderer；
- TDengine 保持原 stable、每变量子表、批次和查询语义，并修复同批 `NOW` 主时间戳导致的行覆盖；
- `HisDataForwardWriterBase` 不再强制声明 `GetOrmClient()`，关系型 SQL/mirror writer 通过显式 capability 提供该能力；
- TDengine QueryOnly 构造不会连接或创建目标 database，建库只发生在 `InitTableAsync`。

### 真实 Docker 环境

| 数据库 | 镜像 | 容器 | 宿主端口 |
|---|---|---|---|
| MySQL | `mysql:8.4` | `torm-test-mysql` | `3307` |
| PostgreSQL | `postgres:17-alpine` | `torm-test-postgres` | `5434` |
| SQL Server | `mcr.microsoft.com/mssql/server:2022-latest` | `torm-test-sqlserver` | `14333` |
| QuestDB | `questdb/questdb:8.2.2` | `torm-test-questdb` | REST `19000`、ILP `19009`、PGWire `18812` |
| IoTDB | `apache/iotdb:2.0.8-standalone` | `torm-test-iotdb` | RPC `16667` / `6667` |
| TDengine | `tdengine/tsdb:3.4.2.5` | `torm-test-tdengine` | Native `16030`、WebSocket `16041` |

固定账号、密码和连接串保存在：

- `test/TORM.Test/docker-test.env`；
- `ThingsGatewayRuntime/test/ThingsGatewayRuntime.Test/docker-test.env`；
- `test/TORM.Test/docker-compose.yml`；
- `test/TORM.Test/README.docker-tests.md`。

### 自动实测结果

1. TORM 完整 Release 测试：`3808/3808` 通过，`0` 失败，`0` 跳过，耗时 `2m48s`；
2. Gateway 完整 Release 测试（`SmartAssemblyIsEnabled=false`，避免测试程序集绑定混淆后内部符号）：`3789` 通过，`0` 失败，`2` 跳过，总计 `3791`，耗时 `1m31s`；
3. Gateway 正式 SmartAssembly Release 构建成功，只有仓库已有的 OPC UA preview 包 `NU5104` 警告；
4. TDengine 原生客户端定向测试覆盖 WebSocket DDL/DML、row reader、stable/subtable/KEEP、Schemaless 和字面量，共 `5/5` 通过；
5. Gateway QuestDB/TDengine 原生默认与自定义 SQL 定向测试共 `6/6` 通过；
6. Gateway TDengine capability、QueryOnly、默认写入、分页、时间过滤、原始序列、INTERVAL 聚合和自定义分组子表共 `5/5` 通过；
7. 两个跳过项是仓库原有的 MQTT Collect 四实例实验室和 SyncBridge 四实例实验室测试，不属于三种时序数据库变更。
8. TORM 原生客户端分层定向测试 `30/30` 通过；Gateway 模板、capability 和三库 writer 分层定向测试 `33/33` 通过。

### 发布前独立门禁

以下项目依赖完整发布宿主、浏览器会话、跨平台 RID 或固定性能机，未用当前本地 API/Docker 测试冒充完成：

- Web 界面创建目标、保存配置、触发写入、查询/导出和实例核对的浏览器闭环；
- 100,000 行、1,000,000 行查询、10,000 子表和 16 并发 writer 的固定资源性能复测；
- Linux Native TDengine RID、trim 和 NativeAOT 发布 smoke test；
- 两个显式跳过的四实例实验室套件。

在这些独立发布门禁也完成并保存证据前，本文状态是“代码与本地真实数据库验收完成”，不是“全部发布验收完成”。
