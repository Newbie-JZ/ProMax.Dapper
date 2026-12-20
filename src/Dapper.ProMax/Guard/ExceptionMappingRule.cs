namespace Dapper.ProMax.Guard;

/// <summary>
/// 异常映射规则：谓词命中时，用工厂生成目标中立异常。
/// 规则按注册顺序判定，首个命中即生效；无命中时按选项决定是否走默认兜底。
/// </summary>
public sealed class ExceptionMappingRule
{
    /// <summary>创建规则。</summary>
    /// <param name="name">规则名（用于诊断与去重）。</param>
    /// <param name="predicate">异常判定（会遍历 InnerException 链）。</param>
    /// <param name="factory">目标异常工厂。</param>
    public ExceptionMappingRule(
        string name,
        Func<Exception, bool> predicate,
        Func<Exception, Exception> factory)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("规则名不能为空。", nameof(name));
        Name = name;
        Predicate = predicate ?? throw new ArgumentNullException(nameof(predicate));
        Factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    /// <summary>规则名。</summary>
    public string Name { get; }

    /// <summary>异常判定。</summary>
    public Func<Exception, bool> Predicate { get; }

    /// <summary>目标异常工厂。</summary>
    public Func<Exception, Exception> Factory { get; }
}
