//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TORM
{
    /// <summary>
    /// 查询
    /// </summary>
    public static class QueryableHelper
    {
        /// <summary>
        /// 设置排序和动态筛选
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="query"></param>
        /// <param name="input"></param>
        /// <returns></returns>
        public static IOrmQueryable<T> GetDynamicQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(this IOrmQueryable<T> query, BasePageInput input) where T : class
        {
            return query.OrderBy(input.SortField).WhereIF(input.ConditionalModel != null, input.ConditionalModel!.GetFilterLambda<T>());
        }
    }
}