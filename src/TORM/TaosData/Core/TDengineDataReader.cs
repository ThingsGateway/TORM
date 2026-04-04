//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Collections;
using System.Data;
using System.Data.Common;
using TDengine.Driver;

namespace TDengineAdo
{
    /// <summary>
    /// TDengine数据读取器实现
    /// </summary>
    public class TDengineDataReader : DbDataReader
    {
        private IRows _rows;
        private int _fieldCount;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="rows">数据行接口</param>
        public TDengineDataReader(IRows rows)
        {
            _rows = rows;
            _fieldCount = rows.FieldCount;
        }

        /// <summary>
        /// 获取架构表
        /// </summary>
        /// <returns>架构表</returns>
        [UnconditionalSuppressMessage("Trimming", "IL2111", Justification = "<Pending>")]
        public override DataTable GetSchemaTable()
        {
            var schemaTable = new DataTable();
            if (_fieldCount > 0)
            {
                var columns = schemaTable.Columns;

                var columnName = new DataColumn(SchemaTableColumn.ColumnName, typeof(string));
                var columnOrdinal = new DataColumn(SchemaTableColumn.ColumnOrdinal, typeof(int));
                var columnSize = new DataColumn(SchemaTableColumn.ColumnSize, typeof(int));
#pragma warning disable IL2111 // Method with parameters or return value with `DynamicallyAccessedMembersAttribute` is accessed via reflection. Trimmer can't guarantee availability of the requirements of the method.
                var dataType = new DataColumn(SchemaTableColumn.DataType, typeof(Type));
#pragma warning restore IL2111 // Method with parameters or return value with `DynamicallyAccessedMembersAttribute` is accessed via reflection. Trimmer can't guarantee availability of the requirements of the method.
                var dataTypeName = new DataColumn("DataTypeName", typeof(string));
                var numericPrecision = new DataColumn(SchemaTableColumn.NumericPrecision, typeof(int));
                var numericScale = new DataColumn(SchemaTableColumn.NumericScale, typeof(int));


                columns.Add(columnName);
                columns.Add(columnOrdinal);
                columns.Add(columnSize);
                columns.Add(dataType);
                columns.Add(dataTypeName);
                columns.Add(numericPrecision);
                columns.Add(numericScale);

                for (int i = 0; i < _fieldCount; i++)
                {
                    var schemaRow = schemaTable.NewRow();

                    schemaRow[columnName] = GetName(i);
                    schemaRow[columnOrdinal] = i;
                    schemaRow[columnSize] = GetFieldSize(i);
                    schemaRow[dataType] = GetFieldType(i);
                    schemaRow[dataTypeName] = GetDataTypeName(i);
                    schemaRow[numericPrecision] = _rows.GetFieldPrecision(i);
                    schemaRow[numericScale] = _rows.GetFieldScale(i);
                    schemaTable.Rows.Add(schemaRow);
                }
            }

            return schemaTable;
        }

        /// <summary>
        /// 获取布尔值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>布尔值</returns>
        public override bool GetBoolean(int ordinal) => _rows.GetBoolean(ordinal);

        /// <summary>
        /// 获取字节值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字节值</returns>
        public override byte GetByte(int ordinal) => _rows.GetByte(ordinal);

        /// <summary>
        /// 获取字节数组
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <param name="dataOffset">数据偏移</param>
        /// <param name="buffer">缓冲区</param>
        /// <param name="bufferOffset">缓冲区偏移</param>
        /// <param name="length">长度</param>
        /// <returns>读取的字节数</returns>
        public override long GetBytes(int ordinal, long dataOffset, byte[] buffer, int bufferOffset, int length) =>
            _rows.GetBytes(ordinal, dataOffset, buffer, bufferOffset, length);

        /// <summary>
        /// 获取字符值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字符值</returns>
        public override char GetChar(int ordinal) => _rows.GetChar(ordinal);

        /// <summary>
        /// 获取字符数组
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <param name="dataOffset">数据偏移</param>
        /// <param name="buffer">缓冲区</param>
        /// <param name="bufferOffset">缓冲区偏移</param>
        /// <param name="length">长度</param>
        /// <returns>读取的字符数</returns>
        public override long GetChars(int ordinal, long dataOffset, char[] buffer, int bufferOffset, int length) =>
            _rows.GetChars(ordinal, dataOffset, buffer, bufferOffset, length);

        /// <summary>
        /// 获取数据类型名称
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>数据类型名称</returns>
        public override string GetDataTypeName(int ordinal) => _rows.GetDataTypeName(ordinal);

        /// <summary>
        /// 获取日期时间值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>日期时间值</returns>
        public override DateTime GetDateTime(int ordinal) => _rows.GetDateTime(ordinal);

        /// <summary>
        /// 获取十进制值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>十进制值</returns>
        public override decimal GetDecimal(int ordinal) => _rows.GetDecimal(ordinal);

        /// <summary>
        /// 获取双精度浮点值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>双精度浮点值</returns>
        public override double GetDouble(int ordinal) => _rows.GetDouble(ordinal);

        /// <summary>
        /// 获取字段类型
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字段类型</returns>
        [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)]
        public override Type GetFieldType(int ordinal) => _rows.GetFieldType(ordinal);

        /// <summary>
        /// 获取单精度浮点值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>单精度浮点值</returns>
        public override float GetFloat(int ordinal) => _rows.GetFloat(ordinal);

        /// <summary>
        /// 获取GUID值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>GUID值</returns>
        public override Guid GetGuid(int ordinal) => GetFieldValue<Guid>(ordinal);

        /// <summary>
        /// 获取16位整数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>16位整数值</returns>
        public override short GetInt16(int ordinal) => _rows.GetInt16(ordinal);

        /// <summary>
        /// 获取32位整数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>32位整数值</returns>
        public override int GetInt32(int ordinal) => _rows.GetInt32(ordinal);

        /// <summary>
        /// 获取64位整数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>64位整数值</returns>
        public override long GetInt64(int ordinal) => _rows.GetInt64(ordinal);

        /// <summary>
        /// 获取列名
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>列名</returns>
        public override string GetName(int ordinal) => _rows.GetName(ordinal);

        /// <summary>
        /// 获取字段大小
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字段大小</returns>
        public int GetFieldSize(int ordinal) => _rows.GetFieldSize(ordinal);

        /// <summary>
        /// 获取列序号
        /// </summary>
        /// <param name="name">列名</param>
        /// <returns>列序号</returns>
        public override int GetOrdinal(string name) => _rows.GetOrdinal(name);

        /// <summary>
        /// 获取字符串值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字符串值</returns>
        public override string GetString(int ordinal) => _rows.GetString(ordinal);

        /// <summary>
        /// 获取对象值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>对象值</returns>
        public override object GetValue(int ordinal) => _rows.GetValue(ordinal);

        /// <summary>
        /// 获取所有值
        /// </summary>
        /// <param name="values">值数组</param>
        /// <returns>获取的值数量</returns>
        public override int GetValues(object[] values) => _rows.GetValues(values);

        /// <summary>
        /// 获取日期时间偏移值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>日期时间偏移值</returns>
        public DateTimeOffset GetDateTimeOffset(int ordinal) => _rows.GetDateTimeOffset(ordinal);

        /// <summary>
        /// 判断是否为DBNull
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>是否为DBNull</returns>
        public override bool IsDBNull(int ordinal) => _rows.IsDBNull(ordinal);

        /// <summary>
        /// 字段数量
        /// </summary>
        public override int FieldCount => _fieldCount;

        /// <summary>
        /// 索引器（按序号）
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>值</returns>
        public override object this[int ordinal] => GetValue(ordinal);

        /// <summary>
        /// 索引器（按名称）
        /// </summary>
        /// <param name="name">列名</param>
        /// <returns>值</returns>
        public override object this[string name] => GetValue(GetOrdinal(name));

        /// <summary>
        /// 影响的行数
        /// </summary>
        public override int RecordsAffected => _rows.AffectRows;

        /// <summary>
        /// 是否有行
        /// </summary>
        public override bool HasRows => _rows.HasRows;

        /// <summary>
        /// 是否已关闭
        /// </summary>
        public override bool IsClosed => false;

        /// <summary>
        /// 读取下一个结果
        /// </summary>
        /// <returns>是否有下一个结果</returns>
        public override bool NextResult() => false;

        /// <summary>
        /// 读取下一行
        /// </summary>
        /// <returns>是否有下一行</returns>
        public override bool Read() => _rows.Read();

        /// <summary>
        /// 深度
        /// </summary>
        public override int Depth => 0;

        /// <summary>
        /// 获取枚举器
        /// </summary>
        /// <returns>枚举器</returns>
        public override IEnumerator GetEnumerator() => new DbEnumerator(this, closeReader: false);

        /// <summary>
        /// 关闭读取器
        /// </summary>
        public override void Close() => Dispose(true);

        /// <summary>
        /// 释放资源
        /// </summary>
        /// <param name="disposing">是否释放托管资源</param>
        protected override void Dispose(bool disposing)
        {
            if (_rows == null) return;
            _rows.Dispose();
            _rows = null;
        }
    }
}