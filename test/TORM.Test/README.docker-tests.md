# TORM 数据库集成测试

测试项目的 `docker-compose.yml` 固定启动 MySQL、PostgreSQL、SQL Server、QuestDB 和 Apache IoTDB 2.0.8，连接账号写在同目录的 `docker-test.env`，便于后续复现。

在 `TORM` 仓库根目录执行：

```powershell
docker compose -f test/TORM.Test/docker-compose.yml up -d
docker compose -f test/TORM.Test/docker-compose.yml ps

$env:ORM_TEST_MYSQL = "Server=127.0.0.1;Port=3307;Database=torm_test;Uid=root;Pwd=TormTestMySql_2026!;Allow User Variables=true;AllowLoadLocalInfile=true;"
$env:ORM_TEST_PGSQL = "Host=127.0.0.1;Port=5434;Database=torm_test;Username=postgres;Password=TormTestPg_2026!"
$env:ORM_TEST_SQLSERVER = "Server=127.0.0.1,14333;Database=torm_test;User Id=sa;Password=TormTestSql_2026!A1;TrustServerCertificate=True"
$env:ORM_TEST_QUESTDB = "host=127.0.0.1;port=19000"
$env:ORM_TEST_IOTDB = "DataSource=127.0.0.1;Port=16667;Username=root;Password=root;Model=tree;RootPath=root.thingsgateway;PoolSize=2;FetchSize=128;ConnectionTimeoutInMs=5000;PoolWaitTimeoutInMs=10000;UseSSL=false;Compression=false;ZoneId=UTC"
dotnet test test/TORM.Test/TORM.Test.csproj --configuration Release --settings test/TORM.Test/Integration.runsettings
```

测试项目默认加载同目录 `Test.runsettings`，排除需要预装服务的 `ExternalDatabase` 分类。上面的集成配置不含排除条件，会运行全部用例；仅验证外部数据库时可追加 `--filter 'Category=ExternalDatabase'`。命令行筛选与设置文件中的条件取交集，因此必须同时选择集成配置。未准备服务时显式运行集成分类仍会报错。

Windows Docker Desktop 若对 IoTDB Thrift 帧提前关闭宿主端口转发，可在 IoTDB 容器网络内运行测试进程，并把端口改为容器内部 `6667`；该方式仍连接真实 IoTDB Native RPC，不使用 REST 或模拟连接。

测试完成后可执行 `docker compose -f test/TORM.Test/docker-compose.yml down` 停止容器；数据卷默认保留，便于复用同一组服务。
