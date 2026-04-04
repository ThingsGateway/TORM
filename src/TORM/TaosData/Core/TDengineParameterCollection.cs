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
using System.Data.Common;

namespace TDengineAdo
{
    /// <summary>
    /// TDengine参数集合
    /// </summary>
    public class TDengineParameterCollection : DbParameterCollection
    {
        private readonly List<TDengineParameter> _parameters = new List<TDengineParameter>();

        /// <summary>
        /// 添加参数
        /// </summary>
        /// <param name="value">参数值</param>
        /// <returns>参数索引</returns>
        public override int Add(object value)
        {
            _parameters.Add((TDengineParameter)value);
            return _parameters.Count - 1;
        }

        /// <summary>
        /// 清空参数
        /// </summary>
        public override void Clear()
        {
            _parameters.Clear();
        }

        /// <summary>
        /// 是否包含指定参数
        /// </summary>
        /// <param name="value">参数值</param>
        /// <returns>是否包含</returns>
        public override bool Contains(object value)
        {
            return _parameters.Contains((TDengineParameter)value);
        }

        /// <summary>
        /// 获取参数索引
        /// </summary>
        /// <param name="value">参数值</param>
        /// <returns>索引</returns>
        public override int IndexOf(object value)
        {
            return _parameters.IndexOf((TDengineParameter)value);
        }

        /// <summary>
        /// 插入参数
        /// </summary>
        /// <param name="index">索引位置</param>
        /// <param name="value">参数值</param>
        public override void Insert(int index, object value)
        {
            _parameters.Insert(index, (TDengineParameter)value);
        }

        /// <summary>
        /// 移除参数
        /// </summary>
        /// <param name="value">参数值</param>
        public override void Remove(object value)
        {
            _parameters.Remove((TDengineParameter)value);
        }

        /// <summary>
        /// 按索引移除参数
        /// </summary>
        /// <param name="index">索引</param>
        public override void RemoveAt(int index)
        {
            _parameters.RemoveAt(index);
        }

        /// <summary>
        /// 按名称移除参数
        /// </summary>
        /// <param name="parameterName">参数名称</param>
        public override void RemoveAt(string parameterName)
        {
            RemoveAt(GetIndex(parameterName));
        }

        /// <summary>
        /// 设置参数
        /// </summary>
        /// <param name="index">索引</param>
        /// <param name="value">参数值</param>
        protected override void SetParameter(int index, DbParameter value)
        {
            this[index] = (TDengineParameter)value;
        }

        /// <summary>
        /// 设置参数
        /// </summary>
        /// <param name="parameterName">参数名称</param>
        /// <param name="value">参数值</param>
        protected override void SetParameter(string parameterName, DbParameter value)
        {
            SetParameter(GetIndex(parameterName), value);
        }

        /// <summary>
        /// 参数数量
        /// </summary>
        public override int Count => _parameters.Count;

        /// <summary>
        /// 是否固定大小
        /// </summary>
        public override bool IsFixedSize { get; }

        /// <summary>
        /// 是否只读
        /// </summary>
        public override bool IsReadOnly { get; }

        /// <summary>
        /// 是否同步
        /// </summary>
        public override bool IsSynchronized { get; }

        /// <summary>
        /// 同步根
        /// </summary>
        public override object SyncRoot => ((ICollection)_parameters).SyncRoot;

        /// <summary>
        /// 按名称获取参数索引
        /// </summary>
        /// <param name="parameterName">参数名称</param>
        /// <returns>索引</returns>
        public override int IndexOf(string parameterName)
        {
            for (var index = 0; index < _parameters.Count; index++)
            {
                if (_parameters[index].ParameterName == parameterName)
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// 是否包含指定名称的参数
        /// </summary>
        /// <param name="value">参数名称</param>
        /// <returns>是否包含</returns>
        public override bool Contains(string value)
        {
            return IndexOf(value) != -1;
        }

        /// <summary>
        /// 复制到数组
        /// </summary>
        /// <param name="array">目标数组</param>
        /// <param name="index">起始索引</param>
        public override void CopyTo(Array array, int index)
        {
            _parameters.CopyTo((TDengineParameter[])array, index);
        }

        /// <summary>
        /// 获取枚举器
        /// </summary>
        /// <returns>枚举器</returns>
        public override IEnumerator GetEnumerator()
        {
            return _parameters.GetEnumerator();
        }

        /// <summary>
        /// 按索引获取参数
        /// </summary>
        /// <param name="index">索引</param>
        /// <returns>参数</returns>
        protected override DbParameter GetParameter(int index)
        {
            return this[index];
        }

        /// <summary>
        /// 按名称获取参数
        /// </summary>
        /// <param name="parameterName">参数名称</param>
        /// <returns>参数</returns>
        protected override DbParameter GetParameter(string parameterName)
        {
            var index = GetIndex(parameterName);
            return this[index];
        }

        /// <summary>
        /// 添加参数数组
        /// </summary>
        /// <param name="values">参数数组</param>
        public override void AddRange(Array values)
        {
            List<TDengineParameter> result = new List<TDengineParameter>();

            foreach (var value in values)
            {
                if (value is TDengineParameter parameter)
                {
                    result.Add(parameter);
                }
            }
            _parameters.AddRange(result);
        }

        /// <summary>
        /// 索引器
        /// </summary>
        /// <param name="index">索引</param>
        /// <returns>参数</returns>
        public new virtual TDengineParameter this[int index]
        {
            get => _parameters[index];
            set => _parameters[index] = value;
        }

        /// <summary>
        /// 获取参数索引
        /// </summary>
        /// <param name="parameterName">参数名称</param>
        /// <returns>索引</returns>
        private int GetIndex(string parameterName)
        {
            var index = IndexOf(parameterName);
            if (index == -1)
            {
                throw new IndexOutOfRangeException($"ParameterNotFound{parameterName}");
            }

            return index;
        }

        private int _param_index = 0;

        /// <summary>
        /// 添加带值的参数
        /// </summary>
        /// <param name="value">参数值</param>
        /// <returns>参数</returns>
        public virtual TDengineParameter AddWithValue(object value)
        {
            _param_index++;
            var parameter = new TDengineParameter($"@{_param_index:0000}", value);
            Add(parameter);
            return parameter;
        }

        /// <summary>
        /// 添加带标签的参数
        /// </summary>
        /// <param name="value">参数值</param>
        /// <returns>参数</returns>
        public virtual TDengineParameter AddWithTag(object value)
        {
            _param_index++;
            var parameter = new TDengineParameter($"${_param_index:0000}", value);
            Add(parameter);
            return parameter;
        }

        /// <summary>
        /// 添加带表名的参数
        /// </summary>
        /// <param name="value">参数值</param>
        /// <returns>参数</returns>
        public virtual TDengineParameter AddWithTableName(object value)
        {
            _param_index++;
            var parameter = new TDengineParameter($"#{_param_index:0000}", value);
            Add(parameter);
            return parameter;
        }

        /// <summary>
        /// 添加带名称和值的参数
        /// </summary>
        /// <param name="parameterName">参数名称</param>
        /// <param name="value">参数值</param>
        /// <returns>参数</returns>
        public virtual TDengineParameter AddWithValue(string parameterName, object value)
        {
            var parameter = new TDengineParameter(parameterName, value);
            Add(parameter);
            return parameter;
        }
    }
}