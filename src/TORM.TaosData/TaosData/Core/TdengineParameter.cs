using System.Data;
using System.Data.Common;

namespace TDengine.Data.Client
{
    /// <summary>
    /// 表示 TDengine 参数对象。
    /// </summary>
    public class TDengineParameter : DbParameter
    {
        private string _parameterName = string.Empty;
        private object _value;
        private int? _size;

        /// <summary>
        /// 重置参数的数据库类型。
        /// </summary>
        public override void ResetDbType()
        {
            DbType = DbType.String;
        }

        /// <summary>
        /// 初始化 <see cref="TDengineParameter"/> 类的新实例。
        /// </summary>
        public TDengineParameter()
        {

        }

        /// <summary>
        /// 使用指定的名称和值初始化 <see cref="TDengineParameter"/> 类的新实例。
        /// </summary>
        /// <param name="name">参数的名称。</param>
        /// <param name="value">参数的值。</param>
        /// <exception cref="ArgumentNullException">当参数名称为 null 或空时抛出。</exception>
        public TDengineParameter(string name, object value)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentNullException(nameof(name));
            }

            _parameterName = name;
            _value = value;
        }

        /// <summary>
        /// 获取或设置参数的数据库类型。
        /// </summary>
        public override DbType DbType { get; set; } = DbType.Single;

        /// <summary>
        /// 获取或设置参数的方向。TDengine 仅支持输入参数。
        /// </summary>
        /// <exception cref="ArgumentException">当设置非输入参数方向时抛出。</exception>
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
        /// 获取或设置一个值，指示参数是否可以为 null。
        /// </summary>
        public override bool IsNullable { get; set; }

        /// <summary>
        /// 获取或设置参数的名称。
        /// </summary>
        /// <exception cref="ArgumentNullException">当参数名称为 null 或空时抛出。</exception>
        public override string ParameterName
        {
            get => _parameterName;
            set
            {
                if (string.IsNullOrEmpty(value))
                {
                    throw new ArgumentNullException(nameof(Value));
                }

                _parameterName = value;
            }
        }

        /// <summary>
        /// 获取或设置源列的名称。
        /// </summary>
        public override string SourceColumn { get; set; } = string.Empty;

        /// <summary>
        /// 获取或设置加载 <see cref="Value"/> 时使用的 <see cref="DataRowVersion"/>。
        /// </summary>
        public override DataRowVersion SourceVersion { get; set; }

        /// <summary>
        /// 获取或设置参数的值。
        /// </summary>
        public override object Value
        {
            get => _value;
            set => _value = value;
        }

        /// <summary>
        /// 获取或设置一个值，指示源列是否可为 null。
        /// </summary>
        public override bool SourceColumnNullMapping { get; set; }

        /// <summary>
        /// 获取或设置列中数据的最大大小（以字节为单位）。
        /// </summary>
        /// <returns>列中数据的最大大小（以字节为单位）。默认值从参数值推断。</returns>
        /// <exception cref="ArgumentOutOfRangeException">当设置的大小小于 0 时抛出。</exception>
        public override int Size
        {
            get
            {
                if (_size != null)
                {
                    return _size.Value;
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

                _size = value;
            }
        }
    }
}