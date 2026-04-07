//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using QuestDbDriver;
using Xunit;

namespace ThingsGatewayRuntime.Test.QuestDbTests;

/// <summary>
/// QuestDB客户端测试
/// </summary>
public class QuestDbClientTests
{
    [Fact]
    public void QueryResponse_HasError_ShouldReturnCorrectValue()
    {
        var responseWithError = new QueryResponse { Error = "Some error" };
        var responseWithoutError = new QueryResponse { Error = null };
        var responseWithEmptyError = new QueryResponse { Error = "" };

        Assert.True(responseWithError.HasError);
        Assert.False(responseWithoutError.HasError);
        Assert.False(responseWithEmptyError.HasError);
    }

    [Fact]
    public void ImpResponse_IsSuccess_ShouldReturnCorrectValue()
    {
        var successResponse = new ImpResponse { Status = "OK", Error = null };
        var failedResponse = new ImpResponse { Status = "ERROR", Error = "Some error" };
        var okWithError = new ImpResponse { Status = "OK", Error = "Some error" };

        Assert.True(successResponse.IsSuccess);
        Assert.False(failedResponse.IsSuccess);
        Assert.False(okWithError.IsSuccess);
    }

    [Fact]
    public void ColumnInfo_ShouldSetProperties()
    {
        var columnInfo = new ColumnInfo
        {
            Name = "timestamp",
            Type = "TIMESTAMP"
        };

        Assert.Equal("timestamp", columnInfo.Name);
        Assert.Equal("TIMESTAMP", columnInfo.Type);
    }

    [Fact]
    public void QueryResponse_ShouldSetProperties()
    {
        var response = new QueryResponse
        {
            QueryId = 12345,
            AffectedRowsValue = 100,
            Columns = new List<ColumnInfo>
            {
                new ColumnInfo { Name = "id", Type = "INT" },
                new ColumnInfo { Name = "name", Type = "STRING" }
            }
        };

        Assert.Equal(12345, response.QueryId);
        Assert.Equal(100, response.AffectedRows);
        Assert.Equal(2, response.Columns?.Count);
    }

    [Fact]
    public void ImpResponse_ShouldSetProperties()
    {
        var response = new ImpResponse
        {
            Status = "OK",
            RowsImported = 1000,
            TableName = "test_table"
        };

        Assert.Equal("OK", response.Status);
        Assert.Equal(1000, response.RowsImported);
        Assert.Equal("test_table", response.TableName);
    }

    [Fact]
    public void QuestDbException_ShouldSetMessage()
    {
        var exception = new QuestDbException("Test error");

        Assert.Equal("Test error", exception.Message);
    }

    [Fact]
    public void QuestDbException_ShouldSetMessageAndInnerException()
    {
        var innerException = new InvalidOperationException("Inner error");
        var exception = new QuestDbException("Test error", innerException);

        Assert.Equal("Test error", exception.Message);
        Assert.Same(innerException, exception.InnerException);
    }
}
