namespace TDengine.Driver
{
    /// <summary>
    /// 请求ID生成器
    /// </summary>
    public static class ReqId
    {
        /// <summary>
        /// 获取请求ID
        /// </summary>
        /// <returns>请求ID</returns>
        public static long GetReqId()
        {
            return CommonUtils.GetSingleId();
        }
    }
}