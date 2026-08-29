namespace TDengine.Driver
{
    /// <summary>
    /// 解析taosAdapter返回的动态实例地址。
    /// </summary>
    internal static class AdapterHAHelper
    {
        /// <summary>
        /// 从发现结果中过滤出尚未存在的地址。
        /// </summary>
        /// <param name="existingAddresses">已有故障转移地址</param>
        /// <param name="discoveredInstances">发现的实例端点</param>
        /// <param name="protocol">连接协议</param>
        /// <param name="useSSL">是否使用SSL</param>
        /// <returns>新增的故障转移地址；没有新增地址时返回空值</returns>
        internal static List<FailoverAddress> MergeDiscoveredAddresses(
            IReadOnlyList<FailoverAddress> existingAddresses,
            string[] discoveredInstances,
            string protocol,
            bool useSSL)
        {
            if (discoveredInstances == null || discoveredInstances.Length == 0)
            {
                return null;
            }

            var existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (existingAddresses != null)
            {
                for (var i = 0; i < existingAddresses.Count; i++)
                {
                    if (existingAddresses[i] != null)
                    {
                        existingKeys.Add(existingAddresses[i].CacheKey);
                    }
                }
            }

            List<FailoverAddress> newAddresses = null;
            for (var i = 0; i < discoveredInstances.Length; i++)
            {
                if (!TryParseInstance(discoveredInstances[i], protocol, useSSL, out var address))
                {
                    continue;
                }

                if (!existingKeys.Add(address.CacheKey))
                {
                    continue;
                }

                newAddresses ??= new List<FailoverAddress>();
                newAddresses.Add(address);
            }

            return newAddresses;
        }

        /// <summary>
        /// 将发现结果解析为去重后的故障转移地址列表。
        /// </summary>
        /// <param name="discoveredInstances">发现的实例端点</param>
        /// <param name="protocol">连接协议</param>
        /// <param name="useSSL">是否使用SSL</param>
        /// <returns>有效的故障转移地址；没有有效地址时返回空值</returns>
        internal static List<FailoverAddress> ParseInstances(
            string[] discoveredInstances,
            string protocol,
            bool useSSL)
        {
            if (discoveredInstances == null || discoveredInstances.Length == 0)
            {
                return null;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<FailoverAddress> result = null;
            for (var i = 0; i < discoveredInstances.Length; i++)
            {
                if (!TryParseInstance(discoveredInstances[i], protocol, useSSL, out var address))
                {
                    continue;
                }

                if (!seen.Add(address.CacheKey))
                {
                    continue;
                }

                result ??= new List<FailoverAddress>();
                result.Add(address);
            }

            return result;
        }

        /// <summary>
        /// 解析单个实例端点并验证其端口。
        /// </summary>
        /// <param name="instance">实例端点</param>
        /// <param name="protocol">连接协议</param>
        /// <param name="useSSL">是否使用SSL</param>
        /// <param name="address">解析后的地址</param>
        /// <returns>是否解析成功</returns>
        private static bool TryParseInstance(string instance, string protocol, bool useSSL,
            out FailoverAddress address)
        {
            address = null;
            if (string.IsNullOrWhiteSpace(instance))
            {
                return false;
            }

            try
            {
                HostEndpointParser.ParseHostEndpoint(instance, "list_instances", out var host, out var port,
                    "adapter instance", allowBareIpv6: true);
                if (port <= 0)
                {
                    return false;
                }

                var cacheKey = HostEndpointParser.BuildFailoverCacheKey(protocol, useSSL, host, port);
                address = new FailoverAddress(host, port, cacheKey);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (FormatException)
            {
                return false;
            }
            catch (OverflowException)
            {
                return false;
            }
        }
    }
}
