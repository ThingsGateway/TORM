namespace TDengine.Driver
{
    /// <summary>
    /// 缓存taosAdapter发现的集群地址，供后续连接复用。
    /// </summary>
    internal static class AdapterClusterRegistry
    {
        /// <summary>
        /// 按地址缓存已发现的集群成员。
        /// </summary>
        private static readonly Dictionary<string, List<FailoverAddress>> KnownClusters =
            new Dictionary<string, List<FailoverAddress>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// 保护集群缓存读写的同步锁。
        /// </summary>
        private static readonly object SyncLock = new object();

        /// <summary>
        /// 将种子地址与完整集群地址建立关联，并清理已失效的旧成员。
        /// </summary>
        /// <param name="seedAddresses">用户配置的种子地址</param>
        /// <param name="fullCluster">本次发现的完整集群地址</param>
        internal static void RegisterCluster(IReadOnlyList<FailoverAddress> seedAddresses,
            IReadOnlyList<FailoverAddress> fullCluster)
        {
            if (seedAddresses == null || seedAddresses.Count == 0 || fullCluster == null || fullCluster.Count == 0)
            {
                return;
            }

            lock (SyncLock)
            {
                List<FailoverAddress> oldCluster = null;
                for (var i = 0; i < seedAddresses.Count; i++)
                {
                    var seedKey = seedAddresses[i]?.CacheKey;
                    if (!string.IsNullOrWhiteSpace(seedKey) && KnownClusters.TryGetValue(seedKey, out oldCluster))
                    {
                        break;
                    }
                }

                var newKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < seedAddresses.Count; i++)
                {
                    var key = seedAddresses[i]?.CacheKey;
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        newKeys.Add(key);
                    }
                }

                for (var i = 0; i < fullCluster.Count; i++)
                {
                    var key = fullCluster[i]?.CacheKey;
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        newKeys.Add(key);
                    }
                }

                if (oldCluster != null)
                {
                    var staleKeys = new List<string>();
                    foreach (var pair in KnownClusters)
                    {
                        if (ReferenceEquals(pair.Value, oldCluster) && !newKeys.Contains(pair.Key))
                        {
                            staleKeys.Add(pair.Key);
                        }
                    }

                    for (var i = 0; i < staleKeys.Count; i++)
                    {
                        KnownClusters.Remove(staleKeys[i]);
                    }
                }

                var clusterList = new List<FailoverAddress>(fullCluster);
                foreach (var key in newKeys)
                {
                    KnownClusters[key] = clusterList;
                }
            }
        }

        /// <summary>
        /// 使用已知集群扩展种子地址；没有新成员时保留原始种子列表。
        /// </summary>
        /// <param name="seeds">用户配置的种子地址</param>
        /// <returns>扩展后的集群地址或原始种子地址</returns>
        internal static IReadOnlyList<FailoverAddress> ExpandIfKnown(IReadOnlyList<FailoverAddress> seeds)
        {
            if (seeds == null || seeds.Count == 0)
            {
                return seeds;
            }

            lock (SyncLock)
            {
                for (var i = 0; i < seeds.Count; i++)
                {
                    var key = seeds[i]?.CacheKey;
                    if (!string.IsNullOrWhiteSpace(key) && KnownClusters.TryGetValue(key, out var cluster) &&
                        HasNewMembers(cluster, seeds))
                    {
                        return cluster;
                    }
                }
            }

            return seeds;
        }

        /// <summary>
        /// 判断缓存集群是否包含种子列表之外的地址。
        /// </summary>
        /// <param name="cluster">缓存集群</param>
        /// <param name="seeds">种子地址</param>
        /// <returns>是否存在新增成员</returns>
        private static bool HasNewMembers(List<FailoverAddress> cluster, IReadOnlyList<FailoverAddress> seeds)
        {
            var seedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < seeds.Count; i++)
            {
                var key = seeds[i]?.CacheKey;
                if (!string.IsNullOrWhiteSpace(key))
                {
                    seedKeys.Add(key);
                }
            }

            for (var i = 0; i < cluster.Count; i++)
            {
                var key = cluster[i]?.CacheKey;
                if (!string.IsNullOrWhiteSpace(key) && !seedKeys.Contains(key))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 清空进程级集群缓存。
        /// </summary>
        internal static void Clear()
        {
            lock (SyncLock)
            {
                KnownClusters.Clear();
            }
        }
    }
}
