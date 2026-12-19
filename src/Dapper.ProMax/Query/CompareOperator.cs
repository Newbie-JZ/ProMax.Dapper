namespace Dapper.ProMax.Query;

/// <summary>谓词比较运算符。</summary>
public enum CompareOperator
{
    /// <summary>等于。</summary>
    Equal,

    /// <summary>不等于。</summary>
    NotEqual,

    /// <summary>大于。</summary>
    GreaterThan,

    /// <summary>大于等于。</summary>
    GreaterThanOrEqual,

    /// <summary>小于。</summary>
    LessThan,

    /// <summary>小于等于。</summary>
    LessThanOrEqual,

    /// <summary>模糊匹配（LIKE）。</summary>
    Like,

    /// <summary>包含于集合（IN）。</summary>
    In,

    /// <summary>IS NULL。</summary>
    IsNull,

    /// <summary>IS NOT NULL。</summary>
    IsNotNull
}
