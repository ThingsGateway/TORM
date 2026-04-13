using System.Collections;

namespace TDengine.TMQ
{
    /// <summary>
    /// TDengine TMQ配置基类
    /// </summary>
    public class Config : IEnumerable<KeyValuePair<string, string>>
    {
        /// <summary>
        /// 配置属性字典
        /// </summary>
        protected IDictionary<string, string> properties;

        /// <summary>
        /// 构造函数
        /// </summary>
        public Config()
        {
            this.properties = new Dictionary<string, string>();
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="properties">配置属性字典</param>
        public Config(IDictionary<string, string> properties)
        {
            this.properties = properties;
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="config">配置对象</param>
        public Config(Config config)
        {
            this.properties = config.properties;
        }


        /// <summary>
        /// 使用字符串键/值对设置配置属性
        /// </summary>
        /// <param name="key">配置属性名称</param>
        /// <param name="value">属性值</param>
        public void Set(string key, string value)
        {
            this.properties[key] = value;
        }

        /// <summary>
        /// 根据键获取配置属性值。如果属性未设置则返回null
        /// </summary>
        /// <param name="key">要获取的配置属性</param>
        /// <returns>配置属性值</returns>
        public string Get(string key)
        {
            if (this.properties.TryGetValue(key, out var value))
            {
                return value;
            }
            return null;
        }

        /// <summary>
        /// 根据键获取配置属性值并转换为整数。如果属性未设置则返回null
        /// </summary>
        /// <param name="key">要获取的配置属性</param>
        /// <returns>配置属性值</returns>
        public int? GetInt(string key)
        {
            var result = this.properties[key];
            if (result == null)
            {
                return null;
            }
            return int.Parse(result);

        }

        /// <summary>
        /// 根据键获取配置属性值并转换为布尔值。如果属性未设置则返回null
        /// </summary>
        /// <param name="key">要获取的配置属性</param>
        /// <returns>配置属性值</returns>
        public bool? GetBool(string key)
        {
            var result = this.properties[key];
            if (result == null)
            {
                return null;
            }
            return bool.Parse(result);
        }


        /// <summary>
        /// 使用键/值对设置配置属性（空值检查）
        /// </summary>
        /// <param name="name">属性名称</param>
        /// <param name="val">属性值</param>
        public void SetObject(string name, object val)
        {
            if (val == null)
            {
                this.properties.Remove(name);
                return;
            }

            if (val is System.Enum)
            {
                var stringVal = val.ToString();
                this.properties[name] = stringVal;
            }
            else
            {
                this.properties[name] = val.ToString();
            }
        }

        /// <summary>
        /// 根据键获取配置属性的枚举值
        /// </summary>
        /// <param name="type">配置属性的枚举类型</param>
        /// <param name="key">要获取的配置属性键</param>
        /// <returns>配置属性值</returns>
        public object GetEnum(Type type, string key)
        {
            var result = Get(key);
            if (result == null)
            {
                return null;
            }
            return Enum.Parse(type, result, ignoreCase: true);
        }

        /// <summary>
        /// 获取枚举器
        /// </summary>
        /// <returns>键值对枚举器</returns>
        public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
        {
            return this.properties.GetEnumerator();
        }

        /// <summary>
        /// 获取枚举器
        /// </summary>
        /// <returns>枚举器</returns>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return this.properties.GetEnumerator();
        }
    }
}
