using System.Reflection;
using System.Runtime.ExceptionServices;
using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.Transactions;

/// <summary>
/// DispatchProxy 拦截器：在 await 之后才判定 Commit/Rollback，覆盖 Task/ValueTask 四种返回。
/// </summary>
public class TransactionInterceptor : DispatchProxy
{
    private object _target = null!;
    private IUnitOfWork _unitOfWork = null!;

    /// <summary>把目标实例与工作单元注入代理（由 <see cref="DispatchProxyFactory"/> 调用）。</summary>
    /// <param name="target">真实服务实例。</param>
    /// <param name="unitOfWork">工作单元。</param>
    public void Configure(object target, IUnitOfWork unitOfWork)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod is null) throw new InvalidOperationException("DispatchProxy 未提供方法元数据。");
        var attribute = FindAttribute(targetMethod);
        if (attribute is null) return InvokeTarget(targetMethod, args);

        var options = new TransactionOptions(
            IsolationLevel: attribute.IsolationLevel,
            Timeout: TimeSpan.FromSeconds(attribute.TimeoutSeconds),
            Propagation: attribute.Propagation,
            ReadOnly: attribute.ReadOnly);

        var scope = _unitOfWork.Begin(options);
        CancellationTokenSource? timeoutSource = null;
        try
        {
            if (attribute.TimeoutSeconds > 0 && args is not null)
            {
                var tokenIndex = FindCancellationTokenIndex(targetMethod, args);
                if (tokenIndex >= 0)
                {
                    var original = (CancellationToken)args[tokenIndex]!;
                    timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(original);
                    timeoutSource.CancelAfter(TimeSpan.FromSeconds(attribute.TimeoutSeconds));
                    args[tokenIndex] = timeoutSource.Token;
                }
            }

            var result = InvokeTarget(targetMethod, args);
            return WrapResult(result, targetMethod.ReturnType, scope, timeoutSource);
        }
        catch
        {
            RollbackSync(scope, timeoutSource);
            throw;
        }
    }

    private TransactionalAttribute? FindAttribute(MethodInfo method)
    {
        var attribute = method.GetCustomAttribute<TransactionalAttribute>(inherit: true);
        if (attribute is not null) return attribute;
        foreach (var candidate in _target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
        {
            if (candidate.Name != method.Name) continue;
            attribute = candidate.GetCustomAttribute<TransactionalAttribute>(inherit: true);
            if (attribute is not null) return attribute;
        }
        return null;
    }

    private object? InvokeTarget(MethodInfo method, object?[]? args)
    {
        try
        {
            return method.Invoke(_target, args);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    private static int FindCancellationTokenIndex(MethodInfo method, object?[] args)
    {
        var parameters = method.GetParameters();
        for (var i = 0; i < parameters.Length && i < args.Length; i++)
        {
            if (parameters[i].ParameterType == typeof(CancellationToken)) return i;
        }
        return -1;
    }

    private static object WrapResult(
        object? result, Type returnType, IUnitOfWorkScope scope, CancellationTokenSource? timeoutSource)
    {
        // 用声明返回类型判定，而不是运行时类型：async 状态机的运行时类型是
        // AsyncStateMachineBox<T, TStateMachine>，无法直接与 Task<> 的泛型定义匹配。
        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
        {
            return InvokeGenericWrapper(returnType.GetGenericArguments()[0], result!, scope, timeoutSource);
        }
        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(ValueTask<>))
        {
            var innerType = returnType.GetGenericArguments()[0];
            var asTask = result!.GetType().GetMethod("AsTask", BindingFlags.Instance | BindingFlags.Public)!
                .Invoke(result, null)!;
            var wrappedTask = InvokeGenericWrapper(innerType, asTask, scope, timeoutSource);
            // 代理侧期望 ValueTask<T> 而不是 Task<T>：包装回值任务再装箱返回。
            return Activator.CreateInstance(typeof(ValueTask<>).MakeGenericType(innerType), wrappedTask)!;
        }
        if (returnType == typeof(Task) && result is Task task)
        {
            return WrapTaskAsync(task, scope, timeoutSource);
        }
        if (returnType == typeof(ValueTask) && result is ValueTask valueTask)
        {
            return new ValueTask(WrapTaskAsync(valueTask.AsTask(), scope, timeoutSource));
        }

        // 同步方法：成功才提交，异常必回滚。
        try
        {
            scope.CommitAsync().GetAwaiter().GetResult();
            return result!;
        }
        catch
        {
            scope.RollbackAsync(CancellationToken.None).GetAwaiter().GetResult();
            throw;
        }
        finally
        {
            scope.DisposeAsync().GetAwaiter().GetResult();
            timeoutSource?.Dispose();
        }
    }

    private static object InvokeGenericWrapper(
        Type innerType, object innerTask, IUnitOfWorkScope scope, CancellationTokenSource? timeoutSource)
    {
        var wrapper = typeof(TransactionInterceptor)
            .GetMethod(nameof(WrapGenericTaskAsync), BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(innerType);
        return wrapper.Invoke(null, new[] { innerTask, scope, timeoutSource })!;
    }

    private static async Task WrapTaskAsync(Task inner, IUnitOfWorkScope scope, CancellationTokenSource? timeoutSource)
    {
        try
        {
            await inner.ConfigureAwait(false);
            await scope.CommitAsync().ConfigureAwait(false);
        }
        catch
        {
            await scope.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
        finally
        {
            await scope.DisposeAsync().ConfigureAwait(false);
            timeoutSource?.Dispose();
        }
    }

    private static async Task<TResult> WrapGenericTaskAsync<TResult>(
        Task<TResult> inner, IUnitOfWorkScope scope, CancellationTokenSource? timeoutSource)
    {
        try
        {
            var result = await inner.ConfigureAwait(false);
            await scope.CommitAsync().ConfigureAwait(false);
            return result;
        }
        catch
        {
            await scope.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
        finally
        {
            await scope.DisposeAsync().ConfigureAwait(false);
            timeoutSource?.Dispose();
        }
    }

    private static void RollbackSync(IUnitOfWorkScope scope, CancellationTokenSource? timeoutSource)
    {
        try
        {
            scope.RollbackAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
        catch
        {
            // 回滚失败不掩盖原始异常。
        }
        finally
        {
            scope.DisposeAsync().GetAwaiter().GetResult();
            timeoutSource?.Dispose();
        }
    }
}
