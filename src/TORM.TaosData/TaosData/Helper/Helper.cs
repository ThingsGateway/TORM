

namespace TDengineAdo
{
    /// <summary>
    /// TDengine时间转换帮助类
    /// </summary>
    internal static class Helper
    {
        /// <summary>
        /// 将时间转为19位纳秒
        /// </summary>
        /// <param name="dateTime">日期时间</param>
        /// <returns>19位纳秒时间戳</returns>
        public static long DateTimeToLong19(DateTime dateTime)
        {
            DateTimeOffset dateTimeOffset;

            if (dateTime.Kind == DateTimeKind.Utc)
            {
                dateTimeOffset = new DateTimeOffset(dateTime, TimeSpan.Zero);
            }
            else
            {
                dateTimeOffset = new DateTimeOffset(dateTime.ToUniversalTime());
            }

            long unixTimeSeconds = dateTimeOffset.ToUnixTimeSeconds();
            long nanoseconds = dateTimeOffset.Ticks % TimeSpan.TicksPerSecond * 100;

            return unixTimeSeconds * 1000000000 + nanoseconds;
        }

        /// <summary>
        /// 获取时间根据16位Long
        /// </summary>
        /// <param name="timestampInMicroseconds">16位微秒时间戳</param>
        /// <returns>日期时间</returns>
        public static DateTime Long16ToDateTime(long timestampInMicroseconds)
        {
            long seconds = timestampInMicroseconds / 1000000;
            long microseconds = timestampInMicroseconds % 1000000;

            DateTimeOffset dateTimeOffset = DateTimeOffset.FromUnixTimeSeconds(seconds).AddTicks(microseconds * 10);

            DateTime localDateTime = dateTimeOffset.LocalDateTime;

            return localDateTime;
        }

        /// <summary>
        /// 获取时间根据19位Long
        /// </summary>
        /// <param name="timestampInNanoseconds">19位纳秒时间戳</param>
        /// <returns>日期时间</returns>
        public static DateTime Long19ToDateTime(long timestampInNanoseconds)
        {
            long seconds = timestampInNanoseconds / 1000000000;
            long nanoseconds = timestampInNanoseconds % 1000000000;

            DateTimeOffset dateTimeOffset = DateTimeOffset.FromUnixTimeSeconds(seconds).AddTicks(nanoseconds / 100);

            DateTime localDateTime = dateTimeOffset.LocalDateTime;

            return localDateTime;
        }

        /// <summary>
        /// 将时间转为16位微秒
        /// </summary>
        /// <param name="dateTime">日期时间</param>
        /// <returns>16位微秒时间戳</returns>
        public static long DateTimeToLong16(DateTime dateTime)
        {
            DateTimeOffset dateTimeOffset;

            if (dateTime.Kind == DateTimeKind.Utc)
            {
                dateTimeOffset = new DateTimeOffset(dateTime, TimeSpan.Zero);
            }
            else
            {
                dateTimeOffset = new DateTimeOffset(dateTime.ToUniversalTime());
            }

            long unixTimeSeconds = dateTimeOffset.ToUnixTimeSeconds();
            long microseconds = dateTimeOffset.Ticks % TimeSpan.TicksPerSecond / (TimeSpan.TicksPerMillisecond / 1000);

            return unixTimeSeconds * 1000000 + microseconds;
        }

        /// <summary>
        /// 将本地时间转换为Unix时间戳（毫秒）
        /// </summary>
        /// <param name="dateTime">日期时间</param>
        /// <returns>Unix时间戳（毫秒）</returns>
        public static long ToUnixTimestamp(DateTime dateTime)
        {
            if (dateTime.Kind == DateTimeKind.Utc)
            {
                return new DateTimeOffset(dateTime).ToUnixTimeMilliseconds();
            }
            else
            {
                return new DateTimeOffset(dateTime.ToUniversalTime()).ToUnixTimeMilliseconds();
            }
        }
    }
}
