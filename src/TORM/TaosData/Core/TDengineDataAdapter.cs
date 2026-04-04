//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Data;
using System.Data.Common;
#pragma warning disable CA2000 // 丢失范围之前释放对象

namespace TDengineAdo
{
    /// <summary>
    /// TDengine数据适配器
    /// </summary>
    public class TDengineDataAdapter : IDataAdapter
    {
        private TDengineCommand command;
        private readonly string sql;
        private readonly TDengineConnection _TDengineConnection;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="command">TDengine命令</param>
        public TDengineDataAdapter(TDengineCommand command)
        {
            this.command = command;
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        public TDengineDataAdapter()
        {
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="sql">SQL语句</param>
        /// <param name="_TDengineConnection">TDengine连接</param>
        public TDengineDataAdapter(string sql, TDengineConnection _TDengineConnection)
        {
            this.sql = sql;
            this._TDengineConnection = _TDengineConnection;
        }

        /// <summary>
        /// 选择命令
        /// </summary>
        public TDengineCommand SelectCommand
        {
            get
            {
                if (this.command == null)
                {
                    this.command = new TDengineCommand(this.sql, this._TDengineConnection);
                }
                return this.command;
            }
            set
            {
                this.command = value;
            }
        }

        /// <summary>
        /// 缺失映射操作
        /// </summary>
        public MissingMappingAction MissingMappingAction { get; set; }

        /// <summary>
        /// 缺失架构操作
        /// </summary>
        public MissingSchemaAction MissingSchemaAction { get; set; }

        /// <summary>
        /// 表映射集合
        /// </summary>
        public ITableMappingCollection TableMappings { get; }

        /// <summary>
        /// 填充数据表
        /// </summary>
        /// <param name="dt">数据表</param>
        public void Fill(DataTable dt)
        {
            if (dt == null)
            {
                dt = new DataTable();
            }
            var columns = dt.Columns;
            var rows = dt.Rows;
            using (DbDataReader dr = command.ExecuteReader())
            {
                for (int i = 0; i < dr.FieldCount; i++)
                {
                    string name = dr.GetName(i).Trim();
                    if (!columns.Contains(name))
                        columns.Add(new DataColumn(name, dr.GetFieldType(i)));
                    else
                    {
                        columns.Add(new DataColumn(name + i, dr.GetFieldType(i)));
                    }
                }

                while (dr.Read())
                {
                    DataRow daRow = dt.NewRow();
                    for (int i = 0; i < columns.Count; i++)
                    {
                        daRow[columns[i].ColumnName] = dr.GetValue(i) ?? DBNull.Value;
                    }
                    dt.Rows.Add(daRow);
                }
            }

            dt.AcceptChanges();
        }

        /// <summary>
        /// 填充数据集
        /// </summary>
        /// <param name="ds">数据集</param>
        public void Fill(DataSet ds)
        {
            if (ds == null)
            {
                ds = new DataSet();
            }
            using (DbDataReader dr = command.ExecuteReader())
            {
                do
                {
                    var dt = new DataTable();
                    var columns = dt.Columns;
                    var rows = dt.Rows;
                    for (int i = 0; i < dr.FieldCount; i++)
                    {
                        string name = dr.GetName(i).Trim();
                        if (!columns.Contains(name))
                            columns.Add(new DataColumn(name, dr.GetFieldType(i)));
                        else
                        {
                            columns.Add(new DataColumn(name + i, dr.GetFieldType(i)));
                        }
                    }

                    while (dr.Read())
                    {
                        DataRow daRow = dt.NewRow();
                        for (int i = 0; i < columns.Count; i++)
                        {
                            daRow[columns[i].ColumnName] = dr.GetValue(i);
                        }
                        dt.Rows.Add(daRow);
                    }
                    dt.AcceptChanges();
                    ds.Tables.Add(dt);
                } while (dr.NextResult());
            }
        }

        /// <summary>
        /// 填充数据集
        /// </summary>
        /// <param name="dataSet">数据集</param>
        /// <returns>影响的行数</returns>
        int IDataAdapter.Fill(DataSet dataSet)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// 填充架构
        /// </summary>
        /// <param name="dataSet">数据集</param>
        /// <param name="schemaType">架构类型</param>
        /// <returns>数据表数组</returns>
        [RequiresUnreferencedCode("IDataReader's (built from adapter commands) schema table types cannot be statically analyzed.")]
        public DataTable[] FillSchema(DataSet dataSet, SchemaType schemaType)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// 获取填充参数
        /// </summary>
        /// <returns>数据参数数组</returns>
        public IDataParameter[] GetFillParameters()
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// 更新数据集
        /// </summary>
        /// <param name="dataSet">数据集</param>
        /// <returns>影响的行数</returns>
        [RequiresUnreferencedCode("IDataReader's (built from adapter commands) schema table types cannot be statically analyzed.")]
        public int Update(DataSet dataSet)
        {
            throw new NotImplementedException();
        }
    }
}
