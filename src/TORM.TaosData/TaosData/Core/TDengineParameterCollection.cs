using System.Collections;
using System.Data.Common;

namespace TDengine.Data.Client
{
    /// <summary>
    /// 表示 TDengine 参数集合。
    /// </summary>
    public class TDengineParameterCollection : DbParameterCollection
    {
        private readonly List<TDengineParameter> _parameters = new List<TDengineParameter>();

        /// <summary>
        /// 将指定的参数对象添加到集合中。
        /// </summary>
        /// <param name="value">要添加的参数对象。</param>
        /// <returns>参数在集合中的索引。</returns>
        public override int Add(object value)
        {
            _parameters.Add((TDengineParameter)value);
            return _parameters.Count - 1;
        }

        /// <summary>
        /// 从集合中移除所有参数。
        /// </summary>
        public override void Clear()
        {
            _parameters.Clear();
        }

        /// <summary>
        /// 确定集合中是否包含指定的参数对象。
        /// </summary>
        /// <param name="value">要查找的参数对象。</param>
        /// <returns>如果集合中包含该参数，则为 true；否则为 false。</returns>
        public override bool Contains(object value)
        {
            return _parameters.Contains((TDengineParameter)value);
        }

        /// <summary>
        /// 返回指定参数对象在集合中的索引。
        /// </summary>
        /// <param name="value">要查找的参数对象。</param>
        /// <returns>参数在集合中的索引；如果未找到，则为 -1。</returns>
        public override int IndexOf(object value)
        {
            return _parameters.IndexOf((TDengineParameter)value);
        }

        /// <summary>
        /// 将参数对象插入到集合中的指定位置。
        /// </summary>
        /// <param name="index">插入位置的索引。</param>
        /// <param name="value">要插入的参数对象。</param>
        public override void Insert(int index, object value)
        {
            _parameters.Insert(index, (TDengineParameter)value);
        }

        /// <summary>
        /// 从集合中移除指定的参数对象。
        /// </summary>
        /// <param name="value">要移除的参数对象。</param>
        public override void Remove(object value)
        {
            _parameters.Remove((TDengineParameter)value);
        }

        /// <summary>
        /// 从集合中移除指定索引位置的参数。
        /// </summary>
        /// <param name="index">要移除的参数的索引。</param>
        public override void RemoveAt(int index)
        {
            _parameters.RemoveAt(index);
        }

        /// <summary>
        /// 从集合中移除指定名称的参数。
        /// </summary>
        /// <param name="parameterName">要移除的参数的名称。</param>
        public override void RemoveAt(string parameterName)
        {
            RemoveAt(GetIndex(parameterName));
        }

        /// <summary>
        /// 设置指定索引位置的参数值。
        /// </summary>
        /// <param name="index">参数的索引。</param>
        /// <param name="value">要设置的参数值。</param>
        protected override void SetParameter(int index, DbParameter value)
        {
            this[index] = (TDengineParameter)value;
        }

        /// <summary>
        /// 设置指定名称的参数值。
        /// </summary>
        /// <param name="parameterName">参数的名称。</param>
        /// <param name="value">要设置的参数值。</param>
        protected override void SetParameter(string parameterName, DbParameter value)
        {
            SetParameter(GetIndex(parameterName), value);
        }

        /// <summary>
        /// 获取集合中参数的数量。
        /// </summary>
        public override int Count => _parameters.Count;

        /// <summary>
        /// 获取一个值，指示集合是否具有固定大小。
        /// </summary>
        public override bool IsFixedSize { get; }

        /// <summary>
        /// 获取一个值，指示集合是否为只读。
        /// </summary>
        public override bool IsReadOnly { get; }

        /// <summary>
        /// 获取一个值，指示对集合的访问是否同步。
        /// </summary>
        public override bool IsSynchronized { get; }

        /// <summary>
        /// 获取可用于同步对集合访问的对象。
        /// </summary>
        public override object SyncRoot => ((ICollection)_parameters).SyncRoot;

        /// <summary>
        /// 返回指定名称的参数在集合中的索引。
        /// </summary>
        /// <param name="parameterName">要查找的参数名称。</param>
        /// <returns>参数在集合中的索引；如果未找到，则为 -1。</returns>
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
        /// 确定集合中是否包含指定名称的参数。
        /// </summary>
        /// <param name="value">要查找的参数名称。</param>
        /// <returns>如果集合中包含该参数，则为 true；否则为 false。</returns>
        public override bool Contains(string value)
        {
            return IndexOf(value) != -1;
        }

        /// <summary>
        /// 将集合中的元素复制到数组中，从指定的数组索引开始。
        /// </summary>
        /// <param name="array">要复制到的目标数组。</param>
        /// <param name="index">数组中开始复制的索引。</param>
        public override void CopyTo(Array array, int index)
        {
            _parameters.CopyTo((TDengineParameter[])array, index);
        }

        /// <summary>
        /// 返回循环访问集合的枚举器。
        /// </summary>
        /// <returns>可用于循环访问集合的枚举器。</returns>
        public override IEnumerator GetEnumerator()
        {
            return _parameters.GetEnumerator();
        }

        /// <summary>
        /// 返回指定索引位置的参数。
        /// </summary>
        /// <param name="index">参数的索引。</param>
        /// <returns>指定索引位置的 <see cref="DbParameter"/>。</returns>
        protected override DbParameter GetParameter(int index)
        {
            return this[index];
        }

        /// <summary>
        /// 返回指定名称的参数。
        /// </summary>
        /// <param name="parameterName">参数的名称。</param>
        /// <returns>指定名称的 <see cref="DbParameter"/>。</returns>
        protected override DbParameter GetParameter(string parameterName)
        {
            var index = GetIndex(parameterName);
            return this[index];
        }

        /// <summary>
        /// 将参数数组添加到集合末尾。
        /// </summary>
        /// <param name="values">要添加的参数数组。</param>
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
        /// 获取或设置指定索引位置的参数。
        /// </summary>
        /// <param name="index">参数的索引。</param>
        /// <returns>指定索引位置的 <see cref="TDengineParameter"/>。</returns>
        public new virtual TDengineParameter this[int index]
        {
            get => _parameters[index];
            set => _parameters[index] = value;
        }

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
        /// 添加一个具有指定值的参数。
        /// </summary>
        /// <param name="value">参数的值。</param>
        /// <returns>新添加的 <see cref="TDengineParameter"/>。</returns>
        public virtual TDengineParameter AddWithValue(object value)
        {
            _param_index++;
            var parameter = new TDengineParameter($"@{_param_index:0000}", value);
            Add(parameter);
            return parameter;
        }

        /// <summary>
        /// 添加一个具有指定值的标签参数。
        /// </summary>
        /// <param name="value">标签参数的值。</param>
        /// <returns>新添加的 <see cref="TDengineParameter"/>。</returns>
        public virtual TDengineParameter AddWithTag(object value)
        {
            _param_index++;
            var parameter = new TDengineParameter($"${_param_index:0000}", value);
            Add(parameter);
            return parameter;
        }

        /// <summary>
        /// 添加一个具有指定值的表名参数。
        /// </summary>
        /// <param name="value">表名参数的值。</param>
        /// <returns>新添加的 <see cref="TDengineParameter"/>。</returns>
        public virtual TDengineParameter AddWithTableName(object value)
        {
            _param_index++;
            var parameter = new TDengineParameter($"#{_param_index:0000}", value);
            Add(parameter);
            return parameter;
        }

        /// <summary>
        /// 添加一个具有指定名称和值的参数。
        /// </summary>
        /// <param name="parameterName">参数的名称。</param>
        /// <param name="value">参数的值。</param>
        /// <returns>新添加的 <see cref="TDengineParameter"/>。</returns>
        public virtual TDengineParameter AddWithValue(string parameterName, object value)
        {
            var parameter = new TDengineParameter(parameterName, value);
            Add(parameter);
            return parameter;
        }
    }
}