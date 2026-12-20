using Microsoft.Extensions.Options;

namespace Dapper.ProMax.Guard;

/// <summary>
/// 可配置故障守卫：按 <see cref="FaultGuardOptions.Rules"/> 顺序匹配异常并翻译为对应中立异常。
/// 无规则命中时按选项把驱动无关的瞬时故障翻译为 <see cref="TruthSourceUnavailableException"/>。
/// 宿主可通过 <c>Configure&lt;FaultGuardOptions&gt;</c> 增删规则，无需改 Provider 代码。
/// </summary>
public sealed class ConfigurableFaultGuard : IFaultGuard
{
    private readonly FaultGuardOptions _options;

    /// <summary>创建守卫。</summary>
    /// <param name="options">选项。</param>
    public ConfigurableFaultGuard(IOptions<FaultGuardOptions> options)
        => _options = (options ?? throw new ArgumentNullException(nameof(options))).Value;

    /// <inheritdoc />
    public async Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> work, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (!_options.Enabled) return await work().ConfigureAwait(false);

        try
        {
            return await work().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex);
        }
    }

    /// <summary>按规则翻译异常；未命中且非瞬时故障时原样返回。</summary>
    /// <param name="exception">原始异常。</param>
    /// <returns>翻译后的异常（可能就是原异常）。</returns>
    public Exception Translate(Exception exception)
    {
        if (!_options.Enabled) return exception;

        foreach (var rule in _options.Rules)
        {
            if (!MatchesChain(exception, rule.Predicate)) continue;
            return rule.Factory(exception);
        }

        if (_options.TranslateTransientFallback && IsTransient(exception))
            return new TruthSourceUnavailableException(_options.MessageFactory(exception), exception);

        return exception;
    }

    /// <summary>判断是否为驱动无关的瞬时故障（遍历 InnerException 链）。</summary>
    /// <param name="exception">异常。</param>
    /// <returns>是瞬时故障返回 true。</returns>
    public static bool IsTransient(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is TimeoutException or OperationCanceledException) return true;
        }
        return false;
    }

    private static bool MatchesChain(Exception exception, Func<Exception, bool> predicate)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (predicate(current)) return true;
        }
        return false;
    }
}
