

using System.Collections;
using System.Linq.Expressions;
using System.Reflection;

namespace TORM;

/// <summary>
/// 表达式树到SQL的转换器，支持基本的Lambda条件表达式
/// </summary>
internal sealed class ExpressionToSqlVisitor
{
    private readonly EntityInfo _entityInfo;
    private readonly IDbProvider _dbProvider;
    private readonly List<(string Name, object? Value)> _parameters = [];
    private int _paramIndex;
    /// <summary>只有必然成立的合取比较才可缩小分表目录，OR、NOT、条件和方法调用不推断范围。</summary>
    private bool _collectSplitRange = true;
    /// <summary>与 SQL 参数共用一次求值的时间下界，避免捕获变量再次读取造成漏表。</summary>
    internal DateTime? SplitRangeStart { get; private set; }
    /// <summary>保守包含上界所在桶，严格小于条件仍由数据库 WHERE 判断。</summary>
    internal DateTime? SplitRangeEnd { get; private set; }

    public ExpressionToSqlVisitor(EntityInfo entityInfo, IDbProvider dbProvider)
    {
        _entityInfo = entityInfo;
        _dbProvider = dbProvider;
    }

    /// <summary>
    /// 解析Lambda表达式，返回SQL片段和参数列表
    /// </summary>
    public (string Sql, List<(string Name, object? Value)> Parameters) Resolve(LambdaExpression expression, ref int paramIndex)
    {
        _parameters.Clear();
        SplitRangeStart = null;
        SplitRangeEnd = null;
        _paramIndex = paramIndex;
        var sql = Visit(expression.Body);

        paramIndex = _paramIndex;
        return (sql, [.. _parameters]);
    }

    private string Visit(Expression node)
    {
        var previous = _collectSplitRange;
        _collectSplitRange = previous && node is BinaryExpression range &&
            (range.NodeType == ExpressionType.AndAlso || IsComparisonOperator(range.NodeType) &&
                ((Nullable.GetUnderlyingType(range.Left.Type) ?? range.Left.Type) == typeof(DateTime) ||
                 (Nullable.GetUnderlyingType(range.Right.Type) ?? range.Right.Type) == typeof(DateTime)));
        try
        {
            return node switch
            {
                BinaryExpression binary => VisitBinary(binary),
                UnaryExpression { NodeType: ExpressionType.Not } unary => VisitNot(unary),
                UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unary => Visit(unary.Operand),
                UnaryExpression { NodeType: ExpressionType.Negate or ExpressionType.NegateChecked } unary => VisitArithmetic(unary),
                MethodCallExpression method => VisitMethodCall(method),
                MemberExpression member => VisitMember(member),
                ConstantExpression constant => constant.Value is true ? "1=1" : "1=0",
                ConditionalExpression conditional => VisitConditional(conditional),
                _ => throw new NotSupportedException($"Unsupported expression type: {node.NodeType} ({node.GetType().Name})")
            };
        }
        finally { _collectSplitRange = previous; }
    }

    /// <summary>仅采集原始分表时间列与已求值 DateTime 的直接比较，不解析 SQL 文本或再次执行表达式。</summary>
    private void IncludeSplitRange(EntityColumnInfo column, object? value, string? operation)
    {
        if (!_collectSplitRange || column.PropertyName != _entityInfo.SplitColumn || value is not DateTime boundary)
            return;
        if (operation is ">" or ">=" or "=")
            SplitRangeStart = !SplitRangeStart.HasValue || boundary > SplitRangeStart.Value ? boundary : SplitRangeStart;
        if (operation is "<" or "<=" or "=")
            SplitRangeEnd = !SplitRangeEnd.HasValue || boundary < SplitRangeEnd.Value ? boundary : SplitRangeEnd;
    }

    /// <summary>按成员语义生成 SQL；布尔谓词使用方言固定字面值，捕获值继续参数化。</summary>
    private string VisitMember(MemberExpression member)
    {
        if (IsNullableHasValue(member))
        {
            if (member.Expression is MemberExpression innerMember && IsParameterMember(innerMember))
            {
                var colSql = GetColumnQuotedName(innerMember);
                return $"{colSql} IS NOT NULL";
            }
        }

        if (IsNullableValue(member))
        {
            if (member.Expression is MemberExpression innerMember && IsParameterMember(innerMember))
            {
                return GetColumnQuotedName(innerMember);
            }
        }

        if (IsStringLength(member))
        {
            if (member.Expression is MemberExpression innerMember && IsParameterMember(innerMember))
            {
                var colSql = GetColumnQuotedName(innerMember);
                return _dbProvider.SqlBuilder.GetStringLengthExpression(colSql);
            }
        }

        if (IsParameterMember(member))
        {
            if (member.Type == typeof(bool))
            {
                return $"{GetColumnQuotedName(member)} = {_dbProvider.DbBind.FormatSqlValue(true)}";
            }
        }

        if (IsDateTimeProperty(member, out var propertyName))
        {
            return VisitDateTimeProperty(member, propertyName);
        }

        return AddParameter(Evaluate(member), member.Type);
    }

    private static bool IsNullableHasValue(MemberExpression member)
    {
        return member.Member.Name == "HasValue" && member.Expression != null &&
               Nullable.GetUnderlyingType(member.Expression.Type) != null;
    }

    private static bool IsNullableValue(MemberExpression member)
    {
        return member.Member.Name == "Value" && member.Expression != null &&
               Nullable.GetUnderlyingType(member.Expression.Type) != null;
    }

    private static bool IsDateTimeProperty(MemberExpression member, out string propertyName)
    {
        propertyName = member.Member.Name;
        if (member.Expression == null)
            return false;

        var memberType = member.Expression.Type;
        if (memberType == typeof(DateTime) || memberType == typeof(DateTime?) ||
            memberType == typeof(DateTimeOffset) || memberType == typeof(DateTimeOffset?) ||
            Nullable.GetUnderlyingType(memberType) is Type underlyingType &&
            (underlyingType == typeof(DateTime) || underlyingType == typeof(DateTimeOffset)))
        {
            return propertyName is "Date" or "Year" or "Month" or "Day" or "Hour" or "Minute" or "Second";
        }
        return false;
    }

    private string VisitDateTimeProperty(MemberExpression member, string propertyName)
    {
        var innerExpr = member.Expression!;
        string colSql;

        if (innerExpr is MemberExpression nullableValueExpr && IsNullableValue(nullableValueExpr) &&
            nullableValueExpr.Expression is MemberExpression nullableMember && IsParameterMember(nullableMember))
        {
            colSql = GetColumnQuotedName(nullableMember);
        }
        else if (innerExpr is MemberExpression memExpr && IsParameterMember(memExpr))
        {
            colSql = GetColumnQuotedName(memExpr);
        }
        else if (IsParameterMember(innerExpr))
        {
            var innerMember = GetMemberExpression(innerExpr);
            colSql = GetColumnQuotedName(innerMember);
        }
        else
        {
            colSql = AddParameter(Evaluate(innerExpr), innerExpr.Type);
        }

        return _dbProvider.SqlBuilder.GetDateExtractExpression(colSql, propertyName);
    }

    private static bool IsStringLength(MemberExpression member)
    {
        return member.Member.Name == "Length" && member.Expression != null &&
               member.Expression.Type == typeof(string);
    }

    private string VisitConditional(ConditionalExpression node)
    {
        var testResult = Evaluate(node.Test);
        if (testResult is true)
        {
            return Visit(node.IfTrue);
        }
        return Visit(node.IfFalse);
    }

    /// <summary>否定方法及空值条件；布尔成员的固定假值交给方言格式化，避免无意义的参数绑定。</summary>
    private string VisitNot(UnaryExpression node)
    {
        if (node.Operand is MethodCallExpression methodCall && TryVisitMethodCall(methodCall, negated: true, out var negatedSql))
        {
            return negatedSql;
        }

        if (node.Operand is MemberExpression nullableHasValue && IsNullableHasValue(nullableHasValue) &&
            nullableHasValue.Expression is MemberExpression nullableMember && IsParameterMember(nullableMember))
        {
            return $"{GetColumnQuotedName(nullableMember)} IS NULL";
        }

        if (node.Operand is MemberExpression member && IsParameterMember(member) && member.Type == typeof(bool))
        {
            return $"{GetColumnQuotedName(member)} = {_dbProvider.DbBind.FormatSqlValue(false)}";
        }
        return $"NOT ({Visit(node.Operand)})";
    }

    private string VisitBinary(BinaryExpression node)
    {
        if (node.NodeType is ExpressionType.AndAlso or ExpressionType.OrElse)
        {
            var left = Visit(node.Left);
            var right = Visit(node.Right);
            var op = node.NodeType == ExpressionType.AndAlso ? "AND" : "OR";
            return $"({left}) {op} ({right})";
        }

        var sqlOp = GetSqlOperator(node.NodeType);

        if (sqlOp != null)
        {
            if (IsComparisonOperator(node.NodeType) && ContainsParameterExpression(node.Left) && ContainsParameterExpression(node.Right))
            {
                var leftSql = VisitArithmetic(node.Left);
                var rightSql = VisitArithmetic(node.Right);
                return $"{leftSql} {sqlOp} {rightSql}";
            }

            if (IsParameterMemberExcludingDateTimeProperty(node.Left))
            {
                var member = GetMemberExpression(node.Left);
                var col = FindColumn(member);
                var colSql = _dbProvider.QuoteName(col.ColumnName);
                var value = Evaluate(node.Right);
                IncludeSplitRange(col, value, sqlOp);

                if (value == null)
                    return node.NodeType == ExpressionType.Equal ? $"{colSql} IS NULL" : $"{colSql} IS NOT NULL";

                if (node.NodeType == ExpressionType.Divide && IsIntegerType(col.PropertyType) && IsIntegerType(value.GetType()))
                    return _dbProvider.SqlBuilder.GetIntegerDivideExpression(colSql, AddParameter(value, col.PropertyType));

                return $"{colSql} {sqlOp} {AddParameter(value, col.PropertyType)}";
            }

            if (IsParameterMemberExcludingDateTimeProperty(node.Right))
            {
                var member = GetMemberExpression(node.Right);
                var col = FindColumn(member);
                var colSql = _dbProvider.QuoteName(col.ColumnName);
                var value = Evaluate(node.Left);
                IncludeSplitRange(col, value, GetReversedSqlOperator(node.NodeType));

                if (value == null)
                    return node.NodeType == ExpressionType.Equal ? $"{colSql} IS NULL" : $"{colSql} IS NOT NULL";

                if (node.NodeType == ExpressionType.Divide && IsIntegerType(col.PropertyType) && IsIntegerType(value.GetType()))
                    return _dbProvider.SqlBuilder.GetIntegerDivideExpression(AddParameter(value, col.PropertyType), colSql);

                var reversedOp = GetReversedSqlOperator(node.NodeType);
                return $"{colSql} {reversedOp} {AddParameter(value, col.PropertyType)}";
            }

            if (node.Left is MethodCallExpression || node.Right is MethodCallExpression)
            {
                var leftSql = node.Left is MethodCallExpression mc ? VisitMethodCall(mc) : VisitArithmetic(node.Left);
                var rightSql = node.Right is MethodCallExpression mcRight ? VisitMethodCall(mcRight) : VisitArithmetic(node.Right);
                return $"{leftSql} {sqlOp} {rightSql}";
            }

            if (IsArithmeticOperator(node.NodeType))
            {
                var leftSql = VisitArithmetic(node.Left);
                var rightSql = VisitArithmetic(node.Right);
                if (node.NodeType == ExpressionType.Divide && IsIntegerType(node.Left.Type) && IsIntegerType(node.Right.Type))
                    return $"({_dbProvider.SqlBuilder.GetIntegerDivideExpression(leftSql, rightSql)})";
                return $"({leftSql} {sqlOp} {rightSql})";
            }

            if (IsComparisonOperator(node.NodeType))
            {
                var leftSql = VisitArithmetic(node.Left);
                var rightSql = VisitArithmetic(node.Right);
                return $"{leftSql} {sqlOp} {rightSql}";
            }
        }

        var result = Evaluate(node);
        return result is true ? "1=1" : "1=0";
    }

    private static bool IsComparisonOperator(ExpressionType type)
    {
        return type is ExpressionType.Equal or ExpressionType.NotEqual
            or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual
            or ExpressionType.LessThan or ExpressionType.LessThanOrEqual;
    }

    private string VisitArithmetic(Expression expr)
    {
        if (expr is MemberExpression memberExpr)
        {
            if (IsDateTimeProperty(memberExpr, out _))
            {
                return VisitMember(memberExpr);
            }

            if (IsStringLength(memberExpr) && memberExpr.Expression is MemberExpression innerMem && IsParameterMember(innerMem))
            {
                var colSql = GetColumnQuotedName(innerMem);
                return _dbProvider.SqlBuilder.GetStringLengthExpression(colSql);
            }

            if (IsNullableHasValue(memberExpr) && memberExpr.Expression is MemberExpression nullableMem && IsParameterMember(nullableMem))
            {
                var colSql = GetColumnQuotedName(nullableMem);
                return $"{colSql} IS NOT NULL";
            }

            if (IsNullableValue(memberExpr) && memberExpr.Expression is MemberExpression valueMem && IsParameterMember(valueMem))
            {
                return GetColumnQuotedName(valueMem);
            }
        }

        if (IsParameterMemberExcludingDateTimeProperty(expr))
        {
            var member = GetMemberExpression(expr);
            var col = FindColumn(member);
            return _dbProvider.QuoteName(col.ColumnName);
        }

        if (expr is BinaryExpression { NodeType: ExpressionType.Coalesce } coalesce)
        {
            var leftSql = VisitArithmetic(coalesce.Left);
            var rightSql = VisitArithmetic(coalesce.Right);
            return $"COALESCE({leftSql}, {rightSql})";
        }

        if (expr is UnaryExpression { NodeType: ExpressionType.Negate or ExpressionType.NegateChecked } unary)
        {
            return $"-({VisitArithmetic(unary.Operand)})";
        }

        if (expr is MethodCallExpression methodCall)
        {
            return VisitMethodCall(methodCall);
        }

        if (expr is BinaryExpression binary)
        {
            return VisitBinary(binary);
        }

        var value = Evaluate(expr);
        return AddParameter(value, expr.Type);
    }

    private static bool IsArithmeticOperator(ExpressionType type)
    {
        return type is ExpressionType.Add or ExpressionType.Subtract
            or ExpressionType.Multiply or ExpressionType.Divide or ExpressionType.Modulo;
    }

    private string VisitMethodCall(MethodCallExpression node)
    {
        // string实例方法：Contains/StartsWith/EndsWith（支持1参数和2参数StringComparison重载）
        if (node.Object != null && IsParameterMember(node.Object) && node.Method.DeclaringType == typeof(string))
        {
            var member = GetMemberExpression(node.Object);
            var col = FindColumn(member);
            var colSql = _dbProvider.QuoteName(col.ColumnName);
            var value = node.Arguments.Count > 0 ? Evaluate(node.Arguments[0])?.ToString() ?? string.Empty : string.Empty;
            var comparison = node.Arguments.Count > 1 && (node.Method.Name is "Contains" or "StartsWith" or "EndsWith" or "Equals")
                ? ResolveStringComparison(node.Arguments[1])
                : StringComparison.Ordinal;
            var ignoreCase = comparison is StringComparison.OrdinalIgnoreCase or StringComparison.CurrentCultureIgnoreCase or StringComparison.InvariantCultureIgnoreCase;
            var columnSql = ignoreCase ? _dbProvider.GetCaseInsensitiveColumnExpression(colSql) : colSql;

            return node.Method.Name switch
            {
                "Contains" => BuildLikeSql(columnSql, $"%{EscapeLikePattern(value)}%", ignoreCase),
                "StartsWith" => BuildLikeSql(columnSql, $"{EscapeLikePattern(value)}%", ignoreCase),
                "EndsWith" => BuildLikeSql(columnSql, $"%{EscapeLikePattern(value)}", ignoreCase),
                "Trim" => $"TRIM({colSql})",
                "ToLower" => $"LOWER({colSql})",
                "ToUpper" => $"UPPER({colSql})",
                "Substring" => VisitSubstring(colSql, node),
                "Replace" => VisitReplace(colSql, node),
                "Equals" => BuildEqualsSql(columnSql, value, ignoreCase),
                _ => throw new NotSupportedException($"Unsupported string method: {node.Method.Name}")
            };
        }

        // List<T>.Contains(column) => col IN (...)
        if (node.Method.Name == "Contains" && node.Object != null && !IsParameterMember(node.Object)
            && node.Arguments.Count == 1 && ContainsParameterExpression(node.Arguments[0]))
        {
            return VisitListContains(node.Object, node.Arguments[0]);
        }

        // Enumerable.Contains(list, column) 静态扩展方法
        if (node.Method.Name == "Contains" && node.Object == null
            && node.Arguments.Count == 2 && !ContainsParameterExpression(node.Arguments[0]) && ContainsParameterExpression(node.Arguments[1]))
        {
            return VisitListContains(node.Arguments[0], node.Arguments[1]);
        }

        // string.IsNullOrEmpty(column) => (col IS NULL OR col = '')
        if (node.Method.Name == "IsNullOrEmpty" && node.Method.DeclaringType == typeof(string)
            && node.Arguments.Count == 1 && IsParameterMember(node.Arguments[0]))
        {
            var member = GetMemberExpression(node.Arguments[0]);
            var colSql = _dbProvider.QuoteName(FindColumn(member).ColumnName);
            return $"({colSql} IS NULL OR {colSql} = '')";
        }

        // 作为值计算
        if (node.Method.Name == "IsNullOrWhiteSpace" && node.Method.DeclaringType == typeof(string)
            && node.Arguments.Count == 1 && IsParameterMember(node.Arguments[0]))
        {
            var member = GetMemberExpression(node.Arguments[0]);
            var colSql = _dbProvider.QuoteName(FindColumn(member).ColumnName);
            return $"({colSql} IS NULL OR TRIM({colSql}) = '')";
        }

        if (IsSupportedMathMethod(node))
        {
            return VisitMathMethod(node);
        }

        return AddParameter(Evaluate(node), node.Type);
    }

    /// <summary>
    /// 解析字符串比较方式，并拒绝无法映射到数据库的动态值。
    /// </summary>
    private static StringComparison ResolveStringComparison(Expression expression)
    {
        var value = expression is ConstantExpression constant
            ? constant.Value
            : EvaluateStatic(expression);
        if (value is not StringComparison comparison)
            throw new NotSupportedException("StringComparison must be a constant or evaluable value.");

        return comparison switch
        {
            StringComparison.CurrentCulture or StringComparison.CurrentCultureIgnoreCase or
            StringComparison.InvariantCulture or StringComparison.InvariantCultureIgnoreCase or
            StringComparison.Ordinal or StringComparison.OrdinalIgnoreCase => comparison,
            _ => throw new NotSupportedException($"Unsupported StringComparison value: {comparison}")
        };
    }

    /// <summary>
    /// 计算比较方式参数，避免将数据库列作为可执行表达式。
    /// </summary>
    private static object? EvaluateStatic(Expression expression)
    {
        try
        {
            return Expression.Lambda<Func<object?>>(Expression.Convert(expression, typeof(object))).Compile()();
        }
        catch (Exception ex)
        {
            throw new NotSupportedException("StringComparison must be a constant or evaluable value.", ex);
        }
    }

    /// <summary>
    /// 构建带通配符转义和忽略大小写策略的LIKE条件。
    /// </summary>
    private string BuildLikeSql(string columnSql, string pattern, bool ignoreCase, bool negated = false)
    {
        var parameter = AddParameter(pattern, typeof(string));
        var likeOperator = ignoreCase ? _dbProvider.CaseInsensitiveLikeOperator : "LIKE";
        var op = negated ? $"NOT {likeOperator}" : likeOperator;
        return $"{columnSql} {op} {parameter}{_dbProvider.SqlBuilder.LikeEscapeClause}";
    }

    /// <summary>
    /// 构建不区分大小写等值条件；当方言使用 ILIKE 时转义通配符以保持等值语义。
    /// </summary>
    private string BuildEqualsSql(string columnSql, string value, bool ignoreCase, bool negated = false)
    {
        var op = negated
            ? (ignoreCase ? _dbProvider.CaseInsensitiveInequalityOperator : "<>")
            : (ignoreCase ? _dbProvider.CaseInsensitiveEqualityOperator : "=");
        var requiresLikeEscape = ignoreCase && op.Contains("ILIKE", StringComparison.OrdinalIgnoreCase);
        var parameterValue = requiresLikeEscape ? EscapeLikePattern(value) : value;
        var parameter = AddParameter(parameterValue, typeof(string));
        return $"{columnSql} {op} {parameter}{(requiresLikeEscape ? _dbProvider.SqlBuilder.LikeEscapeClause : string.Empty)}";
    }

    /// <summary>
    /// 转义LIKE模式中的转义符和通配符，使字面值保持字面匹配语义。
    /// </summary>
    private static string EscapeLikePattern(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
    }

    private bool TryVisitMethodCall(MethodCallExpression node, bool negated, [NotNullWhen(true)] out string? sql)
    {
        if (node.Object != null && IsParameterMember(node.Object) && node.Method.DeclaringType == typeof(string))
        {
            var member = GetMemberExpression(node.Object);
            var col = FindColumn(member);
            var colSql = _dbProvider.QuoteName(col.ColumnName);
            var value = node.Arguments.Count > 0 ? Evaluate(node.Arguments[0])?.ToString() ?? string.Empty : string.Empty;
            var comparison = node.Arguments.Count > 1 && (node.Method.Name is "Contains" or "StartsWith" or "EndsWith" or "Equals")
                ? ResolveStringComparison(node.Arguments[1])
                : StringComparison.Ordinal;
            var ignoreCase = comparison is StringComparison.OrdinalIgnoreCase or StringComparison.CurrentCultureIgnoreCase or StringComparison.InvariantCultureIgnoreCase;
            var columnSql = ignoreCase ? _dbProvider.GetCaseInsensitiveColumnExpression(colSql) : colSql;

            sql = node.Method.Name switch
            {
                "Contains" => BuildLikeSql(columnSql, $"%{EscapeLikePattern(value)}%", ignoreCase, negated),
                "StartsWith" => BuildLikeSql(columnSql, $"{EscapeLikePattern(value)}%", ignoreCase, negated),
                "EndsWith" => BuildLikeSql(columnSql, $"%{EscapeLikePattern(value)}", ignoreCase, negated),
                "Equals" => BuildEqualsSql(columnSql, value, ignoreCase, negated),
                _ => null
            };

            return sql != null;
        }

        if (node.Method.Name == "Contains" && node.Object != null && !IsParameterMember(node.Object)
            && node.Arguments.Count == 1 && ContainsParameterExpression(node.Arguments[0]))
        {
            sql = VisitListContains(node.Object, node.Arguments[0], negated);
            return true;
        }

        if (node.Method.Name == "Contains" && node.Object == null
            && node.Arguments.Count == 2 && !ContainsParameterExpression(node.Arguments[0]) && ContainsParameterExpression(node.Arguments[1]))
        {
            sql = VisitListContains(node.Arguments[0], node.Arguments[1], negated);
            return true;
        }

        if ((node.Method.Name == "IsNullOrEmpty" || node.Method.Name == "IsNullOrWhiteSpace") && node.Method.DeclaringType == typeof(string)
            && node.Arguments.Count == 1 && IsParameterMember(node.Arguments[0]))
        {
            var member = GetMemberExpression(node.Arguments[0]);
            var colSql = _dbProvider.QuoteName(FindColumn(member).ColumnName);
            var emptySql = node.Method.Name == "IsNullOrWhiteSpace" ? $"TRIM({colSql})" : colSql;
            sql = negated
                ? $"({colSql} IS NOT NULL AND {emptySql} <> '')"
                : $"({colSql} IS NULL OR {emptySql} = '')";
            return true;
        }

        sql = null;
        return false;
    }

    private string VisitSubstring(string colSql, MethodCallExpression node)
    {
        var startIndex = Convert.ToInt32(Evaluate(node.Arguments[0]));
        var length = node.Arguments.Count > 1 ? Convert.ToInt32(Evaluate(node.Arguments[1])) : -1;
        var sqlStartIndex = startIndex + 1;
        return _dbProvider.SqlBuilder.GetSubstringExpression(colSql, sqlStartIndex, length);
    }

    private string VisitReplace(string colSql, MethodCallExpression node)
    {
        var oldValue = Evaluate(node.Arguments[0])?.ToString() ?? string.Empty;
        var newValue = Evaluate(node.Arguments[1])?.ToString() ?? string.Empty;
        return $"REPLACE({colSql}, {AddParameter(oldValue, typeof(string))}, {AddParameter(newValue, typeof(string))})";
    }

    private string VisitListContains(Expression listExpression, Expression columnExpression, bool negated = false)
    {
        string colSql;
        Type columnType;

        if (columnExpression is MemberExpression member && IsParameterMemberExcludingDateTimeProperty(member))
        {
            var col = FindColumn(member);
            colSql = _dbProvider.QuoteName(col.ColumnName);
            columnType = col.PropertyType;
        }
        else
        {
            colSql = VisitArithmetic(columnExpression);
            columnType = columnExpression.Type;
        }

        var listValue = Evaluate(listExpression);

        if (listValue is not IEnumerable enumerable)
            throw new InvalidOperationException("IN expression requires collection type");

        var paramNames = new List<string>();
        foreach (var item in enumerable)
        {
            paramNames.Add(AddParameter(item, columnType));
        }

        if (paramNames.Count == 0)
            return negated ? "1=1" : "1=0";

        return $"{colSql} {(negated ? "NOT IN" : "IN")} ({string.Join(", ", paramNames)})";
    }

    private static bool IsSupportedMathMethod(MethodCallExpression node)
    {
        return node.Method.DeclaringType == typeof(Math) &&
               node.Arguments.Count == 1 &&
               node.Method.Name is "Abs" or "Round";
    }

    private string VisitMathMethod(MethodCallExpression node)
    {
        var argumentSql = VisitArithmetic(node.Arguments[0]);
        return node.Method.Name switch
        {
            "Abs" => $"ABS({argumentSql})",
            "Round" => $"ROUND({argumentSql})",
            _ => throw new NotSupportedException($"Unsupported Math method: {node.Method.Name}")
        };
    }

    private string GetColumnQuotedName(MemberExpression member)
    {
        var col = FindColumn(member);
        return _dbProvider.QuoteName(col.ColumnName);
    }

    private EntityColumnInfo FindColumn(MemberExpression member)
    {
        return _entityInfo.ParameterColumnKeys.TryGetValue(member.Member.Name, out var column)
            ? column
            : throw new InvalidOperationException($"Property {member.Member.Name} is not mapped to any column");
    }

    /// <summary>
    /// 添加绑定参数，并在属性声明为枚举时恢复表达式树丢失的枚举身份。
    /// </summary>
    private string AddParameter(object? value, Type propertyType)
    {
        var paramName = $"{_dbProvider.ParameterPrefix}ep_{_paramIndex++}";
        var targetType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        if (value != null && targetType.IsEnum && !value.GetType().IsEnum)
            value = Enum.ToObject(targetType, value);
        var convertedValue = _dbProvider.DbBind.ConvertParameterValue(value, propertyType);
        _parameters.Add((paramName, convertedValue));
        return paramName;
    }

    private static MemberExpression GetMemberExpression(Expression expr)
    {
        return expr switch
        {
            MemberExpression member => member,
            UnaryExpression { NodeType: ExpressionType.Convert } unary => GetMemberExpression(unary.Operand),
            _ => throw new NotSupportedException($"Unable to extract member from expression: {expr}")
        };
    }

    private static bool IsParameterMember(Expression expr)
    {
        return expr switch
        {
            MemberExpression { Expression: ParameterExpression } => true,
            MemberExpression { Expression: MemberExpression inner } => IsParameterMember(inner),
            UnaryExpression { NodeType: ExpressionType.Convert, Operand: var operand } => IsParameterMember(operand),
            _ => false
        };
    }

    private static bool IsParameterMemberExcludingDateTimeProperty(Expression expr)
    {
        if (expr is MemberExpression member)
        {
            if (IsDateTimeProperty(member, out _))
                return false;
            if (IsStringLength(member))
                return false;
            if (IsNullableHasValue(member))
                return false;
            if (IsNullableValue(member))
                return false;
            return IsParameterMember(member);
        }
        return IsParameterMember(expr);
    }

    [UnconditionalSuppressMessage("AOT", "IL2072", Justification = "类型来自表达式树中已知的静态类型")]
    private static object? Evaluate(Expression expr)
    {
        return expr switch
        {
            ConstantExpression constant => constant.Value,
            ParameterExpression => throw new NotSupportedException("Lambda parameter cannot be used in expression evaluation, this usually indicates unexpected expression tree structure"),
            MemberExpression member => EvaluateMember(member),
            UnaryExpression { NodeType: ExpressionType.Convert } unary => Evaluate(unary.Operand),
            MethodCallExpression methodCall => EvaluateMethodCall(methodCall),
            NewExpression newExpr => EvaluateNew(newExpr),
            NewArrayExpression newArray => EvaluateNewArray(newArray),
            ListInitExpression listInit => EvaluateListInit(listInit),
            MemberInitExpression memberInit => EvaluateMemberInit(memberInit),
            ConditionalExpression conditional => Equals(Evaluate(conditional.Test), true) ? Evaluate(conditional.IfTrue) : Evaluate(conditional.IfFalse),
            BinaryExpression { NodeType: ExpressionType.Coalesce } binary => Evaluate(binary.Left) ?? Evaluate(binary.Right),
            DefaultExpression defaultExpr => defaultExpr.Type.IsValueType ? Activator.CreateInstance(defaultExpr.Type) : null,
            _ => throw new NotSupportedException($"Unsupported AOT-compatible expression evaluation: {expr.NodeType} ({expr.GetType().Name})")
        };
    }

    private static object? EvaluateMethodCall(MethodCallExpression mc)
    {
        // 静态扩展方法（object 为 null） && 参数[0] 是闭包变量或数组
        if (mc.Object == null && mc.Arguments.Count >= 1)
        {
            var firstArg = mc.Arguments[0];
            if (firstArg is MemberExpression || firstArg is NewArrayExpression || firstArg is ListInitExpression)
            {
                // 对静态方法，取第一个参数
                var listExpr = mc.Arguments[0];
                return Evaluate(listExpr);
            }
        }

        // 实例方法也处理闭包变量
        if (mc.Object != null && (mc.Object is MemberExpression || mc.Object is NewArrayExpression))
        {
            var obj = Evaluate(mc.Object);
            var args = new object?[mc.Arguments.Count];
            for (int i = 0; i < mc.Arguments.Count; i++)
            {
                var arg = mc.Arguments[i];
                if (ContainsParameterExpression(arg))
                {
                    throw new NotSupportedException($"Using Lambda parameter as argument in method call '{mc.Method.Name}' is not supported");
                }
                args[i] = Evaluate(arg);
            }
            return mc.Method.Invoke(obj, args);
        }

        // 其它方法直接禁止执行
        throw new NotSupportedException($"Unsupported expression method call: {mc.Method}");
    }

    private static bool ContainsParameterExpression(Expression expr)
    {
        return expr switch
        {
            ParameterExpression => true,
            MemberExpression member => ContainsParameterExpression(member.Expression!),
            UnaryExpression unary => ContainsParameterExpression(unary.Operand),
            BinaryExpression binary => ContainsParameterExpression(binary.Left) || ContainsParameterExpression(binary.Right),
            MethodCallExpression methodCall => (methodCall.Object != null && ContainsParameterExpression(methodCall.Object)) ||
                                       methodCall.Arguments.Any(ContainsParameterExpression),
            NewExpression newExpr => newExpr.Arguments.Any(ContainsParameterExpression),
            NewArrayExpression newArray => newArray.Expressions.Any(ContainsParameterExpression),
            ListInitExpression listInit => listInit.Initializers.Any(init => init.Arguments.Any(ContainsParameterExpression)),
            MemberInitExpression memberInit => memberInit.Bindings.Any(binding => binding is MemberAssignment assignment && ContainsParameterExpression(assignment.Expression)),
            ConditionalExpression conditional => ContainsParameterExpression(conditional.Test) || ContainsParameterExpression(conditional.IfTrue) || ContainsParameterExpression(conditional.IfFalse),
            _ => false
        };
    }

    [UnconditionalSuppressMessage("AOT", "IL2072", Justification = "类型来自表达式树中已知的静态类型")]
    private static object? EvaluateNew(NewExpression ne)
    {
        if (ne.Constructor == null)
            return ne.Type.IsValueType ? Activator.CreateInstance(ne.Type) : null;

        var args = new object?[ne.Arguments.Count];
        for (int i = 0; i < ne.Arguments.Count; i++)
        {
            args[i] = Evaluate(ne.Arguments[i]);
        }
        return ne.Constructor.Invoke(args);
    }

    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "elementType来自表达式树中已知的静态类型")]
    private static Array? EvaluateNewArray(NewArrayExpression na)
    {
        var elementType = na.Type.GetElementType()!;
        var values = new object?[na.Expressions.Count];
        for (int i = 0; i < na.Expressions.Count; i++)
        {
            values[i] = Evaluate(na.Expressions[i]);
        }
        var array = Array.CreateInstance(elementType, values.Length);
        for (int i = 0; i < values.Length; i++)
        {
            array.SetValue(values[i], i);
        }
        return array;
    }

    private static object? EvaluateListInit(ListInitExpression li)
    {
        var list = EvaluateNew(li.NewExpression);
        foreach (var init in li.Initializers)
        {
            var args = new object?[init.Arguments.Count];
            for (int i = 0; i < init.Arguments.Count; i++)
            {
                args[i] = Evaluate(init.Arguments[i]);
            }
            init.AddMethod.Invoke(list, args);
        }
        return list;
    }

    private static object? EvaluateMemberInit(MemberInitExpression mi)
    {
        var obj = EvaluateNew(mi.NewExpression);
        foreach (var binding in mi.Bindings)
        {
            if (binding is MemberAssignment assignment)
            {
                var value = Evaluate(assignment.Expression);
                SetMemberValue(assignment.Member, obj, value);
            }
        }
        return obj;
    }

    /// <summary>
    /// 求取闭包成员值，并在 AOT 反射路径中还原可空值类型装箱后丢失的 HasValue 与 Value 语义。
    /// </summary>
    private static object? EvaluateMember(MemberExpression member)
    {
        var instance = member.Expression != null ? Evaluate(member.Expression) : null;
        if (IsNullableHasValue(member))
            return instance != null;
        if (IsNullableValue(member))
            return instance ?? throw new InvalidOperationException("Nullable object must have a value.");

        return GetMemberValue(member.Member, instance);
    }

    private static object? GetMemberValue(MemberInfo memberInfo, object? instance)
    {
        return memberInfo switch
        {
            FieldInfo fieldInfo => fieldInfo.GetValueFast(instance),
            PropertyInfo propertyInfo => propertyInfo.GetValueFast(instance),
            _ => throw new NotSupportedException($"Unsupported member type: {memberInfo.MemberType}")
        };
    }

    private static void SetMemberValue(MemberInfo memberInfo, object? instance, object? value)
    {
        switch (memberInfo)
        {
            case FieldInfo fieldInfo: fieldInfo.SetValueFast(instance, value); break;
            case PropertyInfo propertyInfo: propertyInfo.SetValueFast(instance, value); break;
        }
    }

    private static string? GetSqlOperator(ExpressionType type) => type switch
    {
        ExpressionType.Equal => "=",
        ExpressionType.NotEqual => "<>",
        ExpressionType.GreaterThan => ">",
        ExpressionType.GreaterThanOrEqual => ">=",
        ExpressionType.LessThan => "<",
        ExpressionType.LessThanOrEqual => "<=",
        ExpressionType.Add => "+",
        ExpressionType.Subtract => "-",
        ExpressionType.Multiply => "*",
        ExpressionType.Divide => "/",
        ExpressionType.Modulo => "%",
        _ => null
    };

    private static string? GetReversedSqlOperator(ExpressionType type) => type switch
    {
        ExpressionType.Equal => "=",
        ExpressionType.NotEqual => "<>",
        ExpressionType.GreaterThan => "<",
        ExpressionType.GreaterThanOrEqual => "<=",
        ExpressionType.LessThan => ">",
        ExpressionType.LessThanOrEqual => ">=",
        ExpressionType.Add => "+",
        ExpressionType.Subtract => "-",
        ExpressionType.Multiply => "*",
        ExpressionType.Divide => "/",
        ExpressionType.Modulo => "%",
        _ => null
    };

    private static bool IsIntegerType(Type type)
    {
        var underlyingType = Nullable.GetUnderlyingType(type) ?? type;
        return underlyingType == typeof(int) || underlyingType == typeof(long) || underlyingType == typeof(short) || underlyingType == typeof(byte)
            || underlyingType == typeof(uint) || underlyingType == typeof(ulong) || underlyingType == typeof(ushort) || underlyingType == typeof(sbyte);
    }
}
