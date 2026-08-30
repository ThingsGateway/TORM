//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using QuestDbDriver;

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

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
            status = "OK",
            rowsImported = 1000,
            location = "test_table"
        };

        Assert.Equal("OK", response.status);
        Assert.Equal(1000, response.rowsImported);
        Assert.Equal("test_table", response.location);
    }

    /// <summary>
    /// 验证诊断用原始响应不会再次写入QuestDB响应JSON。
    /// </summary>
    [Fact]
    public void ImpResponse_ResponseContent_ShouldBeIgnoredByJson()
    {
        var response = new ImpResponse { status = "OK", ResponseContent = "raw" };

        var json = JsonSerializer.Serialize(response);

        Assert.DoesNotContain(nameof(ImpResponse.ResponseContent), json, StringComparison.Ordinal);
        Assert.DoesNotContain("raw", json, StringComparison.Ordinal);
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

    /// <summary>
    /// 验证CSV导入请求把Schema表单项放在Data之前，并保存服务端原始响应。
    /// </summary>
    [Fact]
    public async Task ImportCsvStreamAsync_ShouldSendSchemaBeforeDataAndKeepRawResponse()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        const string responseBody = "{\"status\":\"OK\",\"location\":\"test\",\"rowsRejected\":0,\"rowsImported\":1,\"header\":true,\"columns\":[]}";
        var captureTask = CaptureSingleRequestAsync(listener, responseBody);
        using var client = new QuestDbClient(new ConnectionStringBuilder($"host=127.0.0.1;port={port}"));
        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("id,ts\n1,2026-08-30T00:00:00.000000Z\n"));

        var response = await client.ImportCsvStreamAsync(csv, "test", "[{\"name\":\"ts\",\"type\":\"TIMESTAMP\"}]", "ts");
        var request = await captureTask;

        var schemaIndex = request.IndexOf("schema", StringComparison.Ordinal);
        var dataIndex = request.IndexOf("data.csv", StringComparison.Ordinal);
        Assert.InRange(schemaIndex, 0, int.MaxValue);
        Assert.True(schemaIndex < dataIndex, request);
        Assert.Equal(responseBody, response.ResponseContent);
    }

    /// <summary>
    /// 验证服务端返回无法反序列化的导入响应时抛出包含原文的明确异常。
    /// </summary>
    [Fact]
    public async Task ImportCsvStreamAsync_InvalidResponse_ShouldThrowWithRawContent()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        const string responseBody = "null";
        var captureTask = CaptureSingleRequestAsync(listener, responseBody);
        using var client = new QuestDbClient(new ConnectionStringBuilder($"host=127.0.0.1;port={port}"));
        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("id\n1\n"));

        var exception = await Assert.ThrowsAsync<QuestDbException>(() => client.ImportCsvStreamAsync(csv, "test"));
        await captureTask;

        Assert.Contains(responseBody, exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// 捕获一个完整HTTP请求并返回指定JSON响应。
    /// </summary>
    private static async Task<string> CaptureSingleRequestAsync(TcpListener listener, string responseBody)
    {
        using var tcpClient = await listener.AcceptTcpClientAsync();
        await using var stream = tcpClient.GetStream();
        var request = await ReadHttpRequestAsync(stream);
        var responseBytes = Encoding.UTF8.GetBytes(responseBody);
        var headers = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {responseBytes.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(headers);
        await stream.WriteAsync(responseBytes);
        await stream.FlushAsync();
        return request;
    }

    /// <summary>
    /// 按Content-Length读取HTTP头和请求体，供表单顺序断言使用。
    /// </summary>
    private static async Task<string> ReadHttpRequestAsync(NetworkStream stream)
    {
        using var buffer = new MemoryStream();
        var bytes = new byte[4096];
        var headerEnd = -1;
        var expectedLength = int.MaxValue;
        while (buffer.Length < expectedLength)
        {
            var read = await stream.ReadAsync(bytes);
            if (read == 0)
                break;
            buffer.Write(bytes, 0, read);

            if (headerEnd >= 0)
                continue;
            var text = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            headerEnd = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (headerEnd < 0)
                continue;
            var contentLengthLine = text[..headerEnd].Split("\r\n").First(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
            var contentLength = int.Parse(contentLengthLine.Split(':', 2)[1].Trim(), System.Globalization.CultureInfo.InvariantCulture);
            expectedLength = headerEnd + 4 + contentLength;
        }
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }
}
