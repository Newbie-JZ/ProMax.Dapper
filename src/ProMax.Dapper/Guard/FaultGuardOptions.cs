namespace ProMax.Dapper.Guard;

/// <summary>
/// 可配置异常适配选项：宿主可增删映射规则、关闭翻译、自定义兜底消息。
/// 规则按注册顺序判定，首个命中生效；厂商 Provider 在注册时追加自己的规则。
/// 宿主 edu-* 规则通过 <see cref="Prepend"/> 插到厂商规则之前，首命中生效，厂商规则保留兜底。
/// </summary>
public sealed class FaultGuardOptions
{
    /// <summary>是否启用异常翻译；关闭时所有异常原样抛出。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 无规则命中时是否把驱动无关的瞬时故障（Timeout / OperationCanceled）翻译为
    /// <see cref="TruthSourceUnavailableException"/>。默认 true。
    /// </summary>
    public bool TranslateTransientFallback { get; set; } = true;

    /// <summary>兜底异常的消息工厂。</summary>
    public Func<Exception, string> MessageFactory { get; set; } =
        ex => $"存储故障：{ex.Message}";

    /// <summary>映射规则集合（有序，首个命中生效）。</summary>
    public IList<ExceptionMappingRule> Rules { get; } = new List<ExceptionMappingRule>();

    /// <summary>追加映射规则；同名规则覆盖（幂等，避免重复注册）。</summary>
    /// <param name="rule">规则。</param>
    public void Add(ExceptionMappingRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        for (var i = 0; i < Rules.Count; i++)
        {
            if (Rules[i].Name != rule.Name) continue;
            Rules[i] = rule;
            return;
        }
        Rules.Add(rule);
    }

    /// <summary>
    /// 宿主优先级前置：把规则插入规则集合最前，首命中生效，厂商规则保留作兜底。
    /// 与 <see cref="Add"/> 不同，不做同名覆盖——宿主 edu-* 规则与厂商规则并存。
    /// </summary>
    /// <param name="rule">要前置的规则。</param>
    public void Prepend(ExceptionMappingRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        Rules.Insert(0, rule);
    }

    /// <summary>追加自定义映射规则。</summary>
    /// <param name="name">规则名。</param>
    /// <param name="predicate">异常判定。</param>
    /// <param name="factory">目标异常工厂。</param>
    public void Map(string name, Func<Exception, bool> predicate, Func<Exception, Exception> factory)
        => Add(new ExceptionMappingRule(name, predicate, factory));

    /// <summary>前置自定义映射规则（宿主优先级，首命中生效）。</summary>
    /// <param name="name">规则名。</param>
    /// <param name="predicate">异常判定。</param>
    /// <param name="factory">目标异常工厂（可生成宿主 Contracts 中的异常类型）。</param>
    public void PrependMap(string name, Func<Exception, bool> predicate, Func<Exception, Exception> factory)
        => Prepend(new ExceptionMappingRule(name, predicate, factory));

    /// <summary>把匹配异常映射为 <see cref="UniqueViolationException"/>。</summary>
    /// <param name="name">规则名。</param>
    /// <param name="predicate">异常判定。</param>
    public void MapUniqueViolation(string name, Func<Exception, bool> predicate)
        => Add(new ExceptionMappingRule(
            name, predicate, ex => new UniqueViolationException(ex.Message, ex)));

    /// <summary>把匹配异常映射为 <see cref="StorageConcurrencyException"/>。</summary>
    /// <param name="name">规则名。</param>
    /// <param name="predicate">异常判定。</param>
    public void MapConcurrency(string name, Func<Exception, bool> predicate)
        => Add(new ExceptionMappingRule(
            name, predicate, ex => new StorageConcurrencyException(ex.Message, ex)));

    /// <summary>按规则名移除规则。</summary>
    /// <param name="name">规则名。</param>
    /// <returns>是否移除成功。</returns>
    public bool Remove(string name)
    {
        for (var i = 0; i < Rules.Count; i++)
        {
            if (Rules[i].Name != name) continue;
            Rules.RemoveAt(i);
            return true;
        }
        return false;
    }
}
