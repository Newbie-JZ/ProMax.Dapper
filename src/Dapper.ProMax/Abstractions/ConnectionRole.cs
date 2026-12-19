namespace Dapper.ProMax.Abstractions;

/// <summary>连接角色：主库或只读副本。</summary>
public enum ConnectionRole
{
    /// <summary>主库（读写）。</summary>
    Primary,

    /// <summary>只读副本。</summary>
    Replica
}
