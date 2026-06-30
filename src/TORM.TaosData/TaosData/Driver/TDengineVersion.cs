namespace TDengine.Driver
{
    /// <summary>
    /// TDengine版本工具类
    /// </summary>
    public static class TDengineVersion
    {
        /// <summary>
        /// 最低支持版本
        /// </summary>
        private static Version MinimumVersion { get; set; } = new Version(3, 3, 6, 0);

        /// <summary>
        /// 解析版本字符串
        /// </summary>
        /// <param name="version">版本字符串</param>
        /// <returns>版本对象</returns>
        /// <exception cref="UnknownVersionException">未知版本异常</exception>
        public static Version ParseVersion(string version)
        {
            if (string.IsNullOrEmpty(version))
            {
                throw new UnknownVersionException(version);
            }

            var parts = version.Split('.');
            if (parts.Length < 4)
            {
                throw new UnknownVersionException(version);
            }

            version = string.Join(".", parts[0], parts[1], parts[2], parts[3]);
            if (!Version.TryParse(version, out var parsedVersion))
            {
                throw new UnknownVersionException(version);
            }

            return parsedVersion;
        }

        /// <summary>
        /// 检查版本兼容性
        /// </summary>
        /// <param name="ver">版本字符串</param>
        /// <exception cref="VersionMismatchException">版本不匹配异常</exception>
        public static void CheckVersionCompatibility(string ver)
        {
            var currentVersion = ParseVersion(ver);
            if (currentVersion < MinimumVersion)
            {
                throw new VersionMismatchException(
                    currentVersion.ToString(),
                    MinimumVersion.ToString());
            }
        }
    }

    /// <summary>
    /// 未知版本异常
    /// </summary>
    public class UnknownVersionException : Exception
    {
        /// <summary>
        /// 版本字符串
        /// </summary>
        public string Version { get; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="version">版本字符串</param>
        public UnknownVersionException(string version)
            : base($"Unknown TDengine version: {version}")
        {
            Version = version;
        }
    }

    /// <summary>
    /// 版本不匹配异常
    /// </summary>
    public class VersionMismatchException : Exception
    {
        /// <summary>
        /// 当前版本
        /// </summary>
        public string CurrentVersion { get; }
        /// <summary>
        /// 最低版本
        /// </summary>
        public string MinimumVersion { get; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="currentVersion">当前版本</param>
        /// <param name="minimumVersion">最低版本</param>
        public VersionMismatchException(string currentVersion, string minimumVersion)
            : base($"Version mismatch. The minimum required TDengine version is {minimumVersion}.")
        {
            CurrentVersion = currentVersion;
            MinimumVersion = minimumVersion;
        }
    }
}