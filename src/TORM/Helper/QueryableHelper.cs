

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
        public static OrmQueryableProvider<T> GetDynamicQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(this OrmQueryableProvider<T> query, BasePageInput input) where T : class
        {
            return query.OrderBy(input.SortField).WhereIF(input.ConditionalModel != null, input.ConditionalModel!.GetFilterLambda<T>());
        }
    }
}