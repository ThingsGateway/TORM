using System.Collections;
using System.Data;
using System.Data.Common;

using TDengine.Driver;

namespace TDengine.Data.Client
{
    /// <summary>
    /// 表示 TDengine 数据读取器。
    /// </summary>
    public class TDengineDataReader : DbDataReader
    {
        private IRows _rows;
        private int _fieldCount;

        /// <summary>
        /// 使用指定的行数据初始化 <see cref="TDengineDataReader"/> 类的新实例。
        /// </summary>
        /// <param name="rows">行数据。</param>
        public TDengineDataReader(IRows rows)
        {
            _rows = rows;
            _fieldCount = rows.FieldCount;
        }

        /// <summary>
        /// 返回一个 <see cref="DataTable"/>，描述 <see cref="TDengineDataReader"/> 的列元数据。
        /// </summary>
        /// <returns>描述列元数据的 <see cref="DataTable"/>。</returns>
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
                var dataType = new DataColumn(SchemaTableColumn.DataType, typeof(Type));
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
        /// 获取指定列的布尔值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的布尔值。</returns>
        public override bool GetBoolean(int ordinal) => _rows.GetBoolean(ordinal);

        /// <summary>
        /// 获取指定列的字节值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的字节值。</returns>
        public override byte GetByte(int ordinal) => _rows.GetByte(ordinal);

        /// <summary>
        /// 从指定列读取字节流。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <param name="dataOffset">字段内开始读取操作的索引。</param>
        /// <param name="buffer">要将字节流读入的缓冲区。</param>
        /// <param name="bufferOffset">缓冲区中开始写入操作的索引。</param>
        /// <param name="length">要读取的最大字节数。</param>
        /// <returns>读取的实际字节数。</returns>
        public override long GetBytes(int ordinal, long dataOffset, byte[] buffer, int bufferOffset, int length) =>
            _rows.GetBytes(ordinal, dataOffset, buffer, bufferOffset, length);

        /// <summary>
        /// 获取指定列的字符值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的字符值。</returns>
        public override char GetChar(int ordinal) => _rows.GetChar(ordinal);

        /// <summary>
        /// 从指定列读取字符流。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <param name="dataOffset">字段内开始读取操作的索引。</param>
        /// <param name="buffer">要将字符流读入的缓冲区。</param>
        /// <param name="bufferOffset">缓冲区中开始写入操作的索引。</param>
        /// <param name="length">要读取的最大字符数。</param>
        /// <returns>读取的实际字符数。</returns>
        public override long GetChars(int ordinal, long dataOffset, char[] buffer, int bufferOffset, int length) =>
            _rows.GetChars(ordinal, dataOffset, buffer, bufferOffset, length);

        /// <summary>
        /// 获取指定列的数据类型名称。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的数据类型名称。</returns>
        public override string GetDataTypeName(int ordinal) => _rows.GetDataTypeName(ordinal);

        /// <summary>
        /// 获取指定列的日期时间值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的日期时间值。</returns>
        public override DateTime GetDateTime(int ordinal) => _rows.GetDateTime(ordinal);

        /// <summary>
        /// 获取指定列的十进制值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的十进制值。</returns>
        public override decimal GetDecimal(int ordinal) => _rows.GetDecimal(ordinal);

        /// <summary>
        /// 获取指定列的双精度浮点数值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的双精度浮点数值。</returns>
        public override double GetDouble(int ordinal) => _rows.GetDouble(ordinal);

        /// <summary>
        /// 获取指定列的数据类型。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的数据类型。</returns>
        [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)]
        public override Type GetFieldType(int ordinal) => _rows.GetFieldType(ordinal);

        /// <summary>
        /// 获取指定列的单精度浮点数值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的单精度浮点数值。</returns>
        public override float GetFloat(int ordinal) => _rows.GetFloat(ordinal);

        /// <summary>
        /// 获取指定列的全局唯一标识符 (GUID) 值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的 GUID 值。</returns>
        public override Guid GetGuid(int ordinal) => GetFieldValue<Guid>(ordinal);

        /// <summary>
        /// 获取指定列的 16 位有符号整数值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的 16 位有符号整数值。</returns>
        public override short GetInt16(int ordinal) => _rows.GetInt16(ordinal);

        /// <summary>
        /// 获取指定列的 32 位有符号整数值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的 32 位有符号整数值。</returns>
        public override int GetInt32(int ordinal) => _rows.GetInt32(ordinal);

        /// <summary>
        /// 获取指定列的 64 位有符号整数值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的 64 位有符号整数值。</returns>
        public override long GetInt64(int ordinal) => _rows.GetInt64(ordinal);

        /// <summary>
        /// 获取指定列的名称。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的名称。</returns>
        public override string GetName(int ordinal) => _rows.GetName(ordinal);

        /// <summary>
        /// 获取指定列的大小。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的大小。</returns>
        public int GetFieldSize(int ordinal) => _rows.GetFieldSize(ordinal);

        /// <summary>
        /// 获取指定列名的列序号。
        /// </summary>
        /// <param name="name">列的名称。</param>
        /// <returns>列的从零开始的序号。</returns>
        public override int GetOrdinal(string name) => _rows.GetOrdinal(name);

        /// <summary>
        /// 获取指定列的字符串值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的字符串值。</returns>
        public override string GetString(int ordinal) => _rows.GetString(ordinal);

        /// <summary>
        /// 获取指定列的值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的值。</returns>
        public override object GetValue(int ordinal) => _rows.GetValue(ordinal);

        /// <summary>
        /// 获取当前行中的所有属性列。
        /// </summary>
        /// <param name="values">要将属性列值复制到的对象数组。</param>
        /// <returns>数组中实例的数量。</returns>
        public override int GetValues(object[] values) => _rows.GetValues(values);

        /// <summary>
        /// 获取指定列的日期时间偏移值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的日期时间偏移值。</returns>
        public DateTimeOffset GetDateTimeOffset(int ordinal) => _rows.GetDateTimeOffset(ordinal);

        /// <summary>
        /// 获取一个值，指示列是否包含不存在或已丢失的值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>如果指定的列等于 <see cref="DBNull"/>，则为 true；否则为 false。</returns>
        public override bool IsDBNull(int ordinal) => _rows.IsDBNull(ordinal);

        /// <summary>
        /// 获取当前行中的列数。
        /// </summary>
        public override int FieldCount => _fieldCount;

        /// <summary>
        /// 获取指定列的值。
        /// </summary>
        /// <param name="ordinal">列的从零开始的序号。</param>
        /// <returns>指定列的值。</returns>
        public override object this[int ordinal] => GetValue(ordinal);

        /// <summary>
        /// 获取指定列名的值。
        /// </summary>
        /// <param name="name">列的名称。</param>
        /// <returns>指定列的值。</returns>
        public override object this[string name] => GetValue(GetOrdinal(name));

        /// <summary>
        /// 获取 SQL 语句的执行所更改、插入或删除的行数。
        /// </summary>
        public override int RecordsAffected => _rows.AffectRows;

        /// <summary>
        /// 获取一个值，指示数据读取器是否包含一行或多行。
        /// </summary>
        public override bool HasRows => _rows.HasRows;

        /// <summary>
        /// 获取一个值，指示数据读取器是否已关闭。
        /// </summary>
        public override bool IsClosed => false;

        /// <summary>
        /// 将读取器推进到下一个结果。
        /// </summary>
        /// <returns>如果存在更多结果集，则为 true；否则为 false。</returns>
        public override bool NextResult() => false;

        /// <summary>
        /// 将读取器推进到下一条记录。
        /// </summary>
        /// <returns>如果存在更多行，则为 true；否则为 false。</returns>
        public override bool Read() => _rows.Read();

        /// <summary>
        /// 获取一个值，指示当前行的嵌套深度。
        /// </summary>
        public override int Depth => 0;

        /// <summary>
        /// 返回循环访问集合的枚举器。
        /// </summary>
        /// <returns>可用于循环访问集合的枚举器。</returns>
        public override IEnumerator GetEnumerator() => new DbEnumerator(this, closeReader: false);

        /// <summary>
        /// 关闭 <see cref="TDengineDataReader"/>。
        /// </summary>
        public override void Close() => Dispose(true);

        /// <summary>
        /// 释放 <see cref="TDengineDataReader"/> 使用的资源。
        /// </summary>
        /// <param name="disposing">如果为 true，则释放托管和非托管资源；否则只释放非托管资源。</param>
        protected override void Dispose(bool disposing)
        {
            if (_rows == null) return;
            _rows.Dispose();
            _rows = null;
        }
    }
}