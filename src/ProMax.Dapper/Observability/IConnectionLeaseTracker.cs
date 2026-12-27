namespace ProMax.Dapper.Observability;

/// <summary>连接借出跟踪契约：登记借出、归还注销。</summary>
public interface IConnectionLeaseTracker
{
    /// <summary>登记会话借出。</summary>
    /// <param name="session">会话实例。</param>
    void Track(object session);

    /// <summary>注销会话（归还连接）。</summary>
    /// <param name="session">会话实例。</param>
    void Untrack(object session);
}
