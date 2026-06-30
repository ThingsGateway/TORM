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

[OrmTable(TableName = "test_Savable")]
public class TestSavableEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Name { get; set; }

    public int Score { get; set; }
}

[OrmTable(TableName = "test_Savable_identity")]
public class TestSavableIdentity
{
    [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    public string? Name { get; set; }

    public int Score { get; set; }
}

[OrmTable(TableName = "test_Savable_unique")]
public class TestSavableUniqueEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    [OrmColumn(ColumnDataType = "VARCHAR(50) UNIQUE")]
    public string? Code { get; set; }

    public string? Name { get; set; }

    public int Score { get; set; }
}

[OrmTable(TableName = "test_Savable_nullable")]
public class TestSavableNullableEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Name { get; set; }

    public int? Score { get; set; }
}
