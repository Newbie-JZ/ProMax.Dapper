using System.Data;
using System.Diagnostics.CodeAnalysis;

namespace ProMax.Dapper.UnitTests;

/// <summary>类型处理器测试用的参数替身。</summary>
internal sealed class FakeParameter : IDbDataParameter
{
    public object? Value { get; set; }
    public DbType DbType { get; set; }
    public ParameterDirection Direction { get; set; }
    public bool IsNullable => true;

    [AllowNull]
    public string ParameterName { get; set; } = string.Empty;

    [AllowNull]
    public string SourceColumn { get; set; } = string.Empty;

    public DataRowVersion SourceVersion { get; set; }
    public byte Precision { get; set; }
    public byte Scale { get; set; }
    public int Size { get; set; }
}
