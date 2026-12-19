namespace Dapper.ProMax.DependencyInjection;

/// <summary>批量默认参数，可被每次调用的 <c>BulkOptions</c> 覆盖。</summary>
public sealed class BulkDefaultsOptions
{
    /// <summary>单批行数，默认 500。</summary>
    public int BatchSize { get; set; } = 500;

    /// <summary>批量路径，默认多值 INSERT。</summary>
    public Bulk.BulkStrategy Strategy { get; set; } = Bulk.BulkStrategy.MultiValueInsert;

    /// <summary>命令超时（秒）。</summary>
    public int TimeoutSeconds { get; set; } = 30;
}
