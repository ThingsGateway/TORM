using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class DbBindTests : OrmTestBase
{
    #region GetDbTypeName Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetDbTypeName_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(string));
        Assert.NotNull(dbTypeName);
        Assert.NotEmpty(dbTypeName);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetDbTypeName_Int(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(int));
        Assert.NotNull(dbTypeName);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetDbTypeName_Long(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(long));
        Assert.NotNull(dbTypeName);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetDbTypeName_Bool(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(bool));
        Assert.NotNull(dbTypeName);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetDbTypeName_DateTime(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(DateTime));
        Assert.NotNull(dbTypeName);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetDbTypeName_Decimal(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(decimal));
        Assert.NotNull(dbTypeName);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetDbTypeName_Guid(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(Guid));
        Assert.NotNull(dbTypeName);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetDbTypeName_ByteArray(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(byte[]));
        Assert.NotNull(dbTypeName);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetDbTypeName_NullableInt(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(int?));
        Assert.NotNull(dbTypeName);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetDbTypeName_Enum(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(TestStatus));
        Assert.NotNull(dbTypeName);
    }

    #endregion

    #region GetClrType Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetClrType_BigInt(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var clrType = db.DbProvider.DbBind.GetClrType("BIGINT");
        Assert.Equal(typeof(long), clrType);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_GetClrType_Varchar(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var clrType = db.DbProvider.DbBind.GetClrType("VARCHAR");
        Assert.Equal(typeof(string), clrType);
    }

    [Theory]
    [InlineData(DatabaseType.SqlServer)]
    [InlineData(DatabaseType.MySql)]
    [InlineData(DatabaseType.PostgreSql)]
    public void DbBind_GetClrType_Int_ReturnsIntForNonSqlite(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var clrType = db.DbProvider.DbBind.GetClrType("INT");
        Assert.Equal(typeof(int), clrType);
    }

    [Fact]
    public void DbBind_GetClrType_Int_Sqlite_ReturnsLong()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var clrType = db.DbProvider.DbBind.GetClrType("INT");
        Assert.Equal(typeof(long), clrType);
    }

    #endregion

    #region ConvertParameterValue Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ConvertParameterValue_Null_ReturnsDbNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ConvertParameterValue(null, typeof(string));
        Assert.Equal(DBNull.Value, result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ConvertParameterValue_DbNull_ReturnsDbNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ConvertParameterValue(DBNull.Value, typeof(string));
        Assert.Equal(DBNull.Value, result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ConvertParameterValue_String_ReturnsString(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ConvertParameterValue("test", typeof(string));
        Assert.Equal("test", result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ConvertParameterValue_Int_ReturnsInt(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ConvertParameterValue(42, typeof(int));
        Assert.Equal(42, result);
    }

    [Theory]
    [InlineData(DatabaseType.SqlServer)]
    [InlineData(DatabaseType.MySql)]
    [InlineData(DatabaseType.Sqlite)]
    public void DbBind_ConvertParameterValue_Bool_ReturnsIntForSqlServerAndMySql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        var trueResult = db.DbProvider.DbBind.ConvertParameterValue(true, typeof(bool));
        var falseResult = db.DbProvider.DbBind.ConvertParameterValue(false, typeof(bool));

        Assert.Equal(1, trueResult);
        Assert.Equal(0, falseResult);
    }

    [Theory]
    [InlineData(DatabaseType.PostgreSql)]
    public void DbBind_ConvertParameterValue_Bool_ReturnsBoolForSqliteAndPostgreSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        var trueResult = db.DbProvider.DbBind.ConvertParameterValue(true, typeof(bool));
        var falseResult = db.DbProvider.DbBind.ConvertParameterValue(false, typeof(bool));

        Assert.Equal(true, trueResult);
        Assert.Equal(false, falseResult);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ConvertParameterValue_Enum_ReturnsIntOrString(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        db.DbProvider.DbBind.EnumAsString = false;

        var result = db.DbProvider.DbBind.ConvertParameterValue(TestStatus.Active, typeof(TestStatus));
        Assert.Equal(0, result);

        db.DbProvider.DbBind.EnumAsString = true;
        var resultStr = db.DbProvider.DbBind.ConvertParameterValue(TestStatus.Inactive, typeof(TestStatus));
        Assert.Equal("Inactive", resultStr);
    }

    #endregion

    #region ConvertToClrValue Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ConvertToClrValue_Null_ReturnsNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ConvertToClrValue(null, typeof(string));
        Assert.Null(result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ConvertToClrValue_DbNull_ReturnsNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ConvertToClrValue(DBNull.Value, typeof(string));
        Assert.Null(result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ConvertToClrValue_IntToBool(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var trueResult = db.DbProvider.DbBind.ConvertToClrValue(1, typeof(bool));
        var falseResult = db.DbProvider.DbBind.ConvertToClrValue(0, typeof(bool));

        Assert.True((bool)trueResult!);
        Assert.False((bool)falseResult!);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ConvertToClrValue_IntToEnum(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ConvertToClrValue(1, typeof(TestStatus));

        Assert.Equal(TestStatus.Inactive, result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ConvertToClrValue_StringToEnum(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ConvertToClrValue("Deleted", typeof(TestStatus));

        Assert.Equal(TestStatus.Deleted, result);
    }

    [Fact]
    public void DbBind_ConvertToClrValue_GuidToGuid()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var guid = Guid.NewGuid();
        var result = db.DbProvider.DbBind.ConvertToClrValue(guid, typeof(Guid));

        Assert.Equal(guid, result);
    }

    [Fact]
    public void DbBind_ConvertToClrValue_StringToGuid_Sqlite()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var guid = Guid.NewGuid();
        var result = db.DbProvider.DbBind.ConvertToClrValue(guid.ToString(), typeof(Guid));

        Assert.Equal(guid, result);
    }

    [Fact]
    public void DbBind_ConvertToClrValue_StringToGuid_MySql()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var guid = Guid.NewGuid();
        var result = db.DbProvider.DbBind.ConvertToClrValue(guid.ToString(), typeof(Guid));

        Assert.Equal(guid, result);
    }

    #endregion

    #region EnumAsString Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_EnumAsString_DefaultFalse(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        Assert.False(db.DbProvider.DbBind.EnumAsString);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_EnumAsString_CanSetTrue(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        db.DbProvider.DbBind.EnumAsString = true;
        Assert.True(db.DbProvider.DbBind.EnumAsString);
    }

    #endregion

    #region ResolveColumnDataType Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ResolveColumnDataType_SingleType_ReturnsAsIs(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("nvarchar(50)");
        Assert.Equal("nvarchar(50)", result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ResolveColumnDataType_Empty_ReturnsAsIs(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("");
        Assert.Equal("", result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbBind_ResolveColumnDataType_Null_ReturnsNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.ResolveColumnDataType(null!);
        Assert.Null(result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_SqlServer_MatchesNvarchar()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("nvarchar(50),varchar(50),TEXT");
        Assert.Equal("nvarchar(50)", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_MySql_MatchesVarchar()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("nvarchar(50),varchar(50),TEXT");
        Assert.Equal("varchar(50)", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_Sqlite_MatchesText()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("TEXT,nvarchar(50),varchar(50)");
        Assert.Equal("TEXT", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_PostgreSql_MatchesVarchar()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("nvarchar(50),varchar(50),TEXT");
        Assert.Equal("varchar(50)", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_SqlServer_MatchesInt()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("INTEGER,int");
        Assert.Equal("int", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_MySql_MatchesInt()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("INTEGER,int");
        Assert.Equal("int", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_Sqlite_MatchesInteger()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("int,INTEGER");
        Assert.Equal("int", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_NoMatch_ReturnsFirst()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("unknowntype1,unknowntype2");
        Assert.Equal("unknowntype1", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_WithSpaces_TrimsCorrectly()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("  nvarchar(50) , varchar(50) , TEXT  ");
        Assert.Equal("nvarchar(50)", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_SqlServer_MatchesDatetime2()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("datetime,datetime2");
        Assert.Equal("datetime", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_MySql_MatchesJson()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("JSON,TEXT");
        Assert.Equal("JSON", result);
    }

    [Fact]
    public void DbBind_ResolveColumnDataType_PostgreSql_MatchesJsonb()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var result = db.DbProvider.DbBind.ResolveColumnDataType("jsonb,JSON,TEXT");
        Assert.Equal("jsonb", result);
    }

    #endregion
}
