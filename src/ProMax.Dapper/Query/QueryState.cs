using System.Linq.Expressions;
using System.Text;
using Dapper;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Query;

/// <summary>
/// 链式查询累积状态：把 Where / OrderBy / Join / Select 累积为参数化 SQL 片段。
/// 值一律参数化，标识符走方言引用；单表与双表共用同一状态对象。
/// </summary>
internal sealed class QueryState
{
    private readonly EntityMetadata _metadata;
    private readonly IDbDialect _dialect;
    private readonly ExpressionCompiler _compiler;
    private readonly Dictionary<string, EntityMetadata> _rightTables = new();
    private JoinVisitor? _joinVisitor;
    private bool _ignoreSoftDelete;

    /// <summary>创建查询状态。</summary>
    /// <param name="metadata">主表元数据。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="ignoreSoftDelete">是否绕过软删过滤。</param>
    public QueryState(EntityMetadata metadata, IDbDialect dialect, bool ignoreSoftDelete)
    {
        _metadata = metadata;
        _dialect = dialect;
        _compiler = new ExpressionCompiler(metadata, dialect);
        _ignoreSoftDelete = ignoreSoftDelete;
        Parameters = new DynamicParameters();
        if (!ignoreSoftDelete && metadata.SoftDeleteKey is { } soft)
        {
            Where.Add($"_softcol_{soft.ColumnName}");
            Parameters.Add("__notDeleted", false);
        }
    }

    /// <summary>参数容器。</summary>
    public DynamicParameters Parameters { get; }

    /// <summary>WHERE 片段集合。</summary>
    public List<string> Where { get; } = [];

    /// <summary>ORDER BY 片段集合。</summary>
    public List<string> Order { get; } = [];

    /// <summary>JOIN 片段集合。</summary>
    public List<string> Joins { get; } = [];

    /// <summary>投影列集合。</summary>
    public List<string> SelectColumns { get; } = [];

    /// <summary>是否 DISTINCT。</summary>
    public bool Distinct { get; set; }

    /// <summary>跳过的行数。</summary>
    public int Skip { get; set; }

    /// <summary>取用的行数。</summary>
    public int Take { get; set; }

    /// <summary>主表别名。</summary>
    public string PrimaryAlias { get; set; } = "t";

    /// <summary>追加单表条件。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="predicate">谓词。</param>
    public void AddWhere<T>(Expression<Func<T, bool>> predicate)
        => Where.Add(_compiler.CompileWhere(predicate, Parameters));

    /// <summary>追加双表条件。</summary>
    /// <typeparam name="T1">主表类型。</typeparam>
    /// <typeparam name="T2">右表类型。</typeparam>
    /// <param name="predicate">双参谓词。</param>
    public void AddWhere<T1, T2>(Expression<Func<T1, T2, bool>> predicate)
        => Where.Add(EnsureJoinVisitor().Compile(predicate.Body));

    /// <summary>追加单表排序。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="key">排序键。</param>
    /// <param name="desc">是否降序。</param>
    public void AddOrder<T>(Expression<Func<T, object?>> key, bool desc)
        => Order.Add($"{_compiler.ResolveKey(key)} {(desc ? "DESC" : "ASC")}");

    /// <summary>登记内连接。</summary>
    /// <typeparam name="T1">主表类型。</typeparam>
    /// <typeparam name="T2">右表类型。</typeparam>
    /// <param name="on">连接条件。</param>
    /// <param name="rightMetadata">右表元数据。</param>
    public void AddJoin<T1, T2>(Expression<Func<T1, T2, bool>> on, EntityMetadata rightMetadata)
    {
        var rightParam = on.Parameters[1].Name ?? "t2";
        PrimaryAlias = on.Parameters[0].Name ?? "t";
        var visitor = EnsureJoinVisitor();
        visitor.RegisterRight<T2>(rightParam, rightMetadata);
        _rightTables[rightParam] = rightMetadata;
        Joins.Add($"INNER JOIN {_dialect.Quote(rightMetadata.TableName)} {rightParam} ON {visitor.Compile(on.Body)}");
    }

    /// <summary>追加双表排序。</summary>
    /// <typeparam name="T1">主表类型。</typeparam>
    /// <typeparam name="T2">右表类型。</typeparam>
    /// <param name="key">双参排序键。</param>
    /// <param name="desc">是否降序。</param>
    public void AddOrder<T1, T2>(Expression<Func<T1, T2, object?>> key, bool desc)
    {
        var body = key.Body is UnaryExpression u ? u.Operand : key.Body;
        if (body is not MemberExpression m) return;
        var rootName = (m.Expression as ParameterExpression)?.Name ?? PrimaryAlias;
        var md = _rightTables.TryGetValue(rootName, out var r) ? r : _metadata;
        var col = md.FindByMemberName(m.Member.Name)?.ColumnName ?? m.Member.Name.ToLowerInvariant();
        Order.Add($"{rootName}.{_dialect.Quote(col)} {(desc ? "DESC" : "ASC")}");
    }

    /// <summary>设置单表投影。</summary>
    /// <typeparam name="TSource">源实体类型。</typeparam>
    /// <typeparam name="TResult">投影类型。</typeparam>
    /// <param name="selector">投影表达式。</param>
    public void SetSelect<TSource, TResult>(Expression<Func<TSource, TResult>> selector)
        => CompileProjection(selector.Body, selector.Parameters[0].Name ?? "t");

    /// <summary>设置双表投影。</summary>
    /// <typeparam name="T1">主表类型。</typeparam>
    /// <typeparam name="T2">右表类型。</typeparam>
    /// <typeparam name="TResult">投影类型。</typeparam>
    /// <param name="selector">投影表达式。</param>
    public void SetSelect<T1, T2, TResult>(Expression<Func<T1, T2, TResult>> selector)
        => CompileProjection(selector.Body, selector.Parameters[0].Name ?? "t");

    /// <summary>解析单表投影列（供 MaxAsync 使用）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <typeparam name="TResult">投影类型。</typeparam>
    /// <param name="selector">成员选择表达式。</param>
    /// <returns>引用后的列名。</returns>
    public string ResolveSelectColumn<T, TResult>(Expression<Func<T, TResult>> selector)
        => _compiler.ResolveSelectColumn(selector);

    /// <summary>构建 SELECT 语句。</summary>
    /// <returns>参数化 SQL。</returns>
    public string BuildSelect()
    {
        var sb = new StringBuilder();
        sb.Append("SELECT ");
        if (Distinct) sb.Append("DISTINCT ");
        sb.Append(SelectColumns.Count > 0 ? string.Join(", ", SelectColumns) : "*");
        sb.Append(" FROM ").Append(_dialect.Quote(_metadata.TableName)).Append(" ").Append(PrimaryAlias);
        foreach (var j in Joins) sb.Append(' ').Append(j);
        if (Where.Count > 0) sb.Append(" WHERE ").Append(ResolveWhere());
        if (Order.Count > 0) sb.Append(" ORDER BY ").Append(string.Join(", ", Order));
        if (Take > 0) sb.Append(" LIMIT ").Append(Take);
        if (Skip > 0) sb.Append(" OFFSET ").Append(Skip);
        return sb.ToString();
    }

    /// <summary>构建 COUNT 语句。</summary>
    /// <returns>参数化 SQL。</returns>
    public string BuildCount()
    {
        var sb = new StringBuilder();
        sb.Append("SELECT COUNT(*) FROM ").Append(_dialect.Quote(_metadata.TableName)).Append(" ").Append(PrimaryAlias);
        foreach (var j in Joins) sb.Append(' ').Append(j);
        if (Where.Count > 0) sb.Append(" WHERE ").Append(ResolveWhere());
        return sb.ToString();
    }

    /// <summary>构建聚合最大值语句。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <typeparam name="TResult">投影类型。</typeparam>
    /// <param name="selector">成员选择表达式。</param>
    /// <returns>参数化 SQL。</returns>
    public string BuildMax<T, TResult>(Expression<Func<T, TResult>> selector)
    {
        var col = _compiler.ResolveSelectColumn(selector);
        var sb = new StringBuilder();
        sb.Append($"SELECT MAX({col}) FROM {_dialect.Quote(_metadata.TableName)} ").Append(PrimaryAlias);
        if (Where.Count > 0) sb.Append(" WHERE ").Append(ResolveWhere());
        return sb.ToString();
    }

    private string ResolveWhere() => string.Join(" AND ", Where.Select(w =>
        w.StartsWith("_softcol_", StringComparison.Ordinal)
            ? $"{PrimaryAlias}.{_dialect.Quote(w["_softcol_".Length..])} = @__notDeleted"
            : w));

    private void CompileProjection(Expression body, string alias)
    {
        var bodyCore = body is UnaryExpression u ? u.Operand : body;
        switch (bodyCore)
        {
            case MemberInitExpression init:
                foreach (var b in init.Bindings.OfType<MemberAssignment>())
                {
                    SelectColumns.Add($"{ProjectColumn(b.Expression, alias)} AS {_dialect.Quote(b.Member.Name)}");
                }
                break;
            case NewExpression neu when neu.Members is not null:
                for (var i = 0; i < neu.Arguments.Count && i < neu.Members.Count; i++)
                {
                    SelectColumns.Add($"{ProjectColumn(neu.Arguments[i], alias)} AS {_dialect.Quote(neu.Members[i].Name)}");
                }
                break;
            case MemberExpression m:
                SelectColumns.Add(ProjectColumn(m, alias));
                break;
            default:
                throw new NotSupportedException($"不支持的投影表达式：{body}");
        }
    }

    private string ProjectColumn(Expression expr, string alias)
    {
        if (expr is UnaryExpression u) expr = u.Operand;
        if (expr is not MemberExpression m) return "NULL";
        Expression? cur = m;
        while (cur is MemberExpression inner) cur = inner.Expression;
        var rootName = (cur as ParameterExpression)?.Name ?? alias;
        if (_rightTables.Count == 0)
            return _dialect.Quote(_metadata.FindByMemberName(m.Member.Name)?.ColumnName ?? m.Member.Name.ToLowerInvariant());
        var md = _rightTables.TryGetValue(rootName, out var r) ? r : _metadata;
        return $"{rootName}.{_dialect.Quote(md.FindByMemberName(m.Member.Name)?.ColumnName ?? m.Member.Name.ToLowerInvariant())}";
    }

    private JoinVisitor EnsureJoinVisitor()
        => _joinVisitor ??= new JoinVisitor(_metadata, Parameters, _dialect);
}
