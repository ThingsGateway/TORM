namespace TDengine.Driver
{
    internal static class FailoverConnector
    {
        internal static bool TryOpen<TConnection>(IReadOnlyList<FailoverAddress> addresses, int retryCount,
            int retryIntervalMs, bool delayBeforeFirstAttempt, FailoverAddress preferredAddress,
            Func<FailoverAddress, TConnection> openConnection,
            out TConnection connection, out FailoverAddressLease lease, out Exception lastException)
            where TConnection : class
        {
            connection = null;
            lease = null;
            lastException = null;
            ArgumentNullException.ThrowIfNull(openConnection);
            ValidateAttempts(addresses, retryCount, retryIntervalMs);

            for (var i = 0; i < retryCount; i++)
            {
                if (retryIntervalMs > 0 && (i > 0 || delayBeforeFirstAttempt))
                    Thread.Sleep(retryIntervalMs);

                foreach (var candidate in GetCandidateLeases(addresses, preferredAddress))
                {
                    try
                    {
                        connection = RequireConnection(candidate, openConnection(candidate.Address));
                        lease = candidate;
                        return true;
                    }
                    catch (Exception ex)
                    {
                        candidate.Dispose();
                        lastException = ex;
                    }
                }
            }

            return false;
        }

        /// <summary>依次等待候选地址握手；每次失败或取消均归还当前地址租约。</summary>
        internal static async Task<(TConnection? Connection, FailoverAddressLease? Lease, Exception? Error)> TryOpenAsync<TConnection>(
            IReadOnlyList<FailoverAddress> addresses, int retryCount, int retryIntervalMs, bool delayBeforeFirstAttempt,
            FailoverAddress? preferredAddress, Func<FailoverAddress, CancellationToken, Task<TConnection>> openConnection,
            CancellationToken cancellationToken) where TConnection : class
        {
            ArgumentNullException.ThrowIfNull(openConnection);
            ValidateAttempts(addresses, retryCount, retryIntervalMs);
            Exception lastException = null;
            for (var i = 0; i < retryCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (retryIntervalMs > 0 && (i > 0 || delayBeforeFirstAttempt))
                    await Task.Delay(retryIntervalMs, cancellationToken).ConfigureAwait(false);

                foreach (var candidate in GetCandidateLeases(addresses, preferredAddress))
                {
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var connection = await openConnection(candidate.Address, cancellationToken).ConfigureAwait(false);
                        return (RequireConnection(candidate, connection), candidate, null);
                    }
                    catch (Exception ex)
                    {
                        candidate.Dispose();
                        cancellationToken.ThrowIfCancellationRequested();
                        lastException = ex;
                    }
                }
            }

            return (null, null, lastException);
        }

        /// <summary>每轮优先尝试原连接地址，再依现有负载选择尚未尝试的候选。</summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000", Justification = "候选地址租约由枚举的调用方接管。")]
        private static IEnumerable<FailoverAddressLease> GetCandidateLeases(
            IReadOnlyList<FailoverAddress> addresses, FailoverAddress? preferredAddress)
        {
            var excludedAddressKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (preferredAddress != null)
            {
                var preferredLease = FailoverAddressCache.AcquireLeast(new[] { preferredAddress }, excludedAddressKeys);
                if (preferredLease != null)
                {
                    excludedAddressKeys.Add(preferredLease.Address.CacheKey);
                    yield return preferredLease;
                }
            }

            while (FailoverAddressCache.AcquireLeast(addresses, excludedAddressKeys) is { } candidate)
            {
                excludedAddressKeys.Add(candidate.Address.CacheKey);
                yield return candidate;
            }
        }

        /// <summary>统一同步及异步调用的地址与重试参数约束。</summary>
        private static void ValidateAttempts(IReadOnlyList<FailoverAddress> addresses, int retryCount, int retryIntervalMs)
        {
            if (addresses == null || addresses.Count == 0)
                throw new ArgumentException("failover addresses is empty", nameof(addresses));
            if (retryCount < 0)
                throw new ArgumentException("retryCount must not be negative", nameof(retryCount));
            if (retryIntervalMs < 0)
                throw new ArgumentException("retryIntervalMs must not be negative", nameof(retryIntervalMs));
        }

        /// <summary>连接工厂未交付客户端时保留对应地址失败信息。</summary>
        private static TConnection RequireConnection<TConnection>(FailoverAddressLease lease, TConnection connection) where TConnection : class
            => connection ?? throw new InvalidOperationException($"openConnection returned null for address {lease.Address?.CacheKey ?? "<null>"}");
    }
}
