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

#pragma warning disable CS8765 // 参数类型的为 Null 性与重写成员不匹配(可能是由于为 Null 性特性)。
namespace TDengineAdo
{
    /// <summary>
    /// TDengine数据库参数实现
    /// </summary>
    public class TDengineParameter : DbParameter
    {
        /// <summary>
        /// 参数值
        /// </summary>
        public object _value { get; set; }

        /// <summary>
        /// 参数名称
        /// </summary>
        public string parameterName;

        /// <summary>
        /// 参数大小
        /// </summary>
        private int? size;

        /// <summary>
        /// 数据库类型
        /// </summary>
        private System.Data.DbType dbType;

        /// <summary>
        /// 是否为微秒精度
        /// </summary>
        public bool IsMicrosecond { get; set; }

        /// <summary>
        /// 是否为纳秒精度
        /// </summary>
        public bool IsNanosecond { get; set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        public TDengineParameter()
        {

        }

        /// <summary>
        /// 重置数据库类型
        /// </summary>
        public override void ResetDbType()
        {
            DbType = DbType.String;
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="parameterName">参数名称</param>
        /// <param name="value">参数值</param>
        /// <param name="dbType">数据库类型</param>
        /// <param name="size">参数大小</param>
        public TDengineParameter(string parameterName, object value, System.Data.DbType dbType = System.Data.DbType.Object, int? size = null)
        {
            this.parameterName = parameterName;
            this._value = value;
            this.size = size;
            this.dbType = dbType;
        }

        /// <summary>
        /// 数据库类型
        /// </summary>
        public override System.Data.DbType DbType
        {
            get { return this.dbType; }
            set { this.dbType = value; }
        }

        /// <summary>
        /// 获取或设置数据的最大大小（以字节为单位）
        /// </summary>
        /// <returns>数据的最大大小（以字节为单位）</returns>
        public override int Size
        {
            get
            {
                if (size != null)
                {
                    return size.Value;
                }

                switch (_value)
                {
                    case string stringValue:
                        return stringValue.Length;
                    case byte[] bytes:
                        return bytes.Length;
                    default:
                        return 0;
                }
            }
            set
            {
                if (value < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, message: "unavailable parameter size");
                }

                size = value;
            }
        }

        /// <summary>
        /// 参数名称
        /// </summary>
        public override string ParameterName
        {
            get => parameterName;
            set
            {
                if (string.IsNullOrEmpty(value))
                {
                    throw new ArgumentNullException(nameof(Value));
                }

                parameterName = value;
            }
        }

        /// <summary>
        /// 参数值
        /// </summary>
        public override object Value
        {
            get { return this._value; }
            set { this._value = value; }
        }

        /// <summary>
        /// 源列名
        /// </summary>
        public override string SourceColumn { get; set; } = string.Empty;

        /// <summary>
        /// 是否可为空
        /// </summary>
        public override bool IsNullable { get; set; }

        /// <summary>
        /// 源版本
        /// </summary>
        public override DataRowVersion SourceVersion { get; set; }

        /// <summary>
        /// 参数方向
        /// </summary>
        public override ParameterDirection Direction
        {
            get => ParameterDirection.Input;
            set
            {
                if (value != ParameterDirection.Input)
                {
                    throw new ArgumentException($"InvalidParameterDirection{value}");
                }
            }
        }

        /// <summary>
        /// 源列空映射
        /// </summary>
        public override bool SourceColumnNullMapping { get; set; }
    }
}