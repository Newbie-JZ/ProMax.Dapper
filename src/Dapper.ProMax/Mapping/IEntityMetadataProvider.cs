namespace Dapper.ProMax.Mapping;

/// <summary>
/// 实体元数据提供者：反射 + 缓存实现的单一真源。
/// </summary>
public interface IEntityMetadataProvider
{
    /// <summary>获取实体元数据。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <returns>元数据。</returns>
    EntityMetadata Get<T>();
}
