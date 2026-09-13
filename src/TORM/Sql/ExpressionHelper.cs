//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Linq.Expressions;

namespace TORM;

internal record struct ProjectionMapping(string SourceProperty, string TargetProperty);

/// <summary>
/// 表达式辅助工具，用于从Lambda表达式中提取属性名
/// </summary>
internal static class ExpressionHelper
{

    public static HashSet<string> ExtractPropertyNames<T, T1>(Expression<Func<T, T1>> expression)
    {
        var body = UnwrapNullableAccess(expression.Body);

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        switch (body)
        {
            // x => new { x.Name, x.Age }
            case NewExpression newExpr:
                foreach (var arg in newExpr.Arguments)
                {
                    if (GetMemberName(arg) is string name)
                        names.Add(name);
                }
                break;

            // x => new SomeType { Name = x.Name, Age = x.Age }
            case MemberInitExpression memberInit:
                foreach (var binding in memberInit.Bindings)
                {
                    names.Add(binding.Member.Name);
                }
                break;

            // x => x.Name
            case MemberExpression member:
                names.Add(member.Member.Name);
                break;

            default:
                throw new NotSupportedException($"Unsupported column selection expression: {body.NodeType}");
        }

        return names;
    }

    public static List<ProjectionMapping> ExtractProjectionMappings<T, TTarget>(Expression<Func<T, TTarget>> expression)
    {
        var body = UnwrapNullableAccess(expression.Body);

        var mappings = new List<ProjectionMapping>();

        switch (body)
        {
            case NewExpression newExpr:
                {
                    var members = newExpr.Members;
                    for (int i = 0; i < newExpr.Arguments.Count; i++)
                    {
                        var sourceName = GetMemberName(newExpr.Arguments[i]);
                        var targetName = members?[i]?.Name ?? sourceName;
                        if (sourceName != null && targetName != null)
                            mappings.Add(new ProjectionMapping(sourceName, targetName));
                    }
                }
                break;

            case MemberInitExpression memberInit:
                foreach (var binding in memberInit.Bindings)
                {
                    if (binding is MemberAssignment assignment)
                    {
                        var sourceName = GetMemberName(assignment.Expression);
                        if (sourceName != null)
                            mappings.Add(new ProjectionMapping(sourceName, binding.Member.Name));
                    }
                }
                break;

            case MemberExpression member:
                mappings.Add(new ProjectionMapping(member.Member.Name, member.Member.Name));
                break;

            default:
                throw new NotSupportedException($"Unsupported projection expression: {body.NodeType}");
        }

        return mappings;
    }

    /// <summary>
    /// 从表达式中提取属性名集合，支持以下形式：
    /// <code>x => x.Name</code>
    /// <code>x => new { x.Name, x.Age }</code>
    /// <code>x => new SomeType { Name = x.Name }</code>
    /// </summary>
    public static HashSet<string> ExtractPropertyNames<T>(Expression<Func<T, object>> expression)
    {
        return ExtractPropertyNames<T, object>(expression);
    }

    private static string? GetMemberName(Expression expr)
    {
        return UnwrapNullableAccess(expr) switch
        {
            MemberExpression member => member.Member.Name,
            _ => null
        };
    }

    /// <summary>
    /// 剥离装箱 Convert 与可空值类型的 Value/HasValue 成员访问，得到底层实体成员表达式；
    /// 使 <c>x => x.NullableProp!.Value</c> 之类投影按 NullableProp 列解析，
    /// 与 ExpressionToSqlVisitor 对 Where 表达式的可空处理语义一致。实体自身的同名成员不受影响。
    /// </summary>
    private static Expression UnwrapNullableAccess(Expression expr)
    {
        while (true)
        {
            switch (expr)
            {
                case UnaryExpression { NodeType: ExpressionType.Convert } unary:
                    expr = unary.Operand;
                    continue;
                case MemberExpression { Expression: not null } member
                    when member.Member.Name == nameof(Nullable<int>.Value)
                        && Nullable.GetUnderlyingType(member.Expression.Type) != null:
                    expr = member.Expression;
                    continue;
                default:
                    return expr;
            }
        }
    }
}
