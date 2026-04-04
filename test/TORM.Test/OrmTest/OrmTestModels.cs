namespace ThingsGatewayRuntime.Test.OrmTest;

public class JsonPayload
{
    public string? Key { get; set; }
    public int Value { get; set; }
}

[OrmTable(TableName = "test_json_entity")]
public class TestJsonEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Name { get; set; }

    [OrmColumn(IsJson = true)]
    public JsonPayload? Payload { get; set; }

    [OrmColumn(IsJson = true)]
    public List<int>? Tags { get; set; }
}

[OrmTable(TableName = "test_saveable")]
public class TestSaveableEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Name { get; set; }

    public int Score { get; set; }
}

[OrmTable(TableName = "test_saveable_identity")]
public class TestSaveableIdentity
{
    [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    public string? Name { get; set; }

    public int Score { get; set; }
}

[OrmTable(TableName = "test_saveable_unique")]
public class TestSaveableUniqueEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    [OrmColumn(ColumnDataType = "VARCHAR(50) UNIQUE")]
    public string? Code { get; set; }

    public string? Name { get; set; }

    public int Score { get; set; }
}

[OrmTable(TableName = "test_saveable_nullable")]
public class TestSaveableNullableEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Name { get; set; }

    public int? Score { get; set; }
}
