namespace ProMax.Dapper.Bulk;

/// <summary>批量写入路径。</summary>
public enum BulkStrategy
{
    /// <summary>参数化多值 INSERT（中小批量，可回读自增 ID）。</summary>
    MultiValueInsert,

    /// <summary>MySqlBulkLoader / LOAD DATA LOCAL INFILE（大批量纯插入）。</summary>
    LoadData
}
