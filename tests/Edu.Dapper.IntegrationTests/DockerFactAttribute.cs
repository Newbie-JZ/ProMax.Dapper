using Xunit;

namespace Edu.Dapper.IntegrationTests;

/// <summary>
/// 需要 Docker 的集成测试：默认跳过，设置 EDU_DAPPER_RUN_INTEGRATION=1 才执行。
/// </summary>
public sealed class DockerFactAttribute : FactAttribute
{
    public DockerFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("EDU_DAPPER_RUN_INTEGRATION") != "1")
        {
            Skip = "需设置 EDU_DAPPER_RUN_INTEGRATION=1 且本机 Docker 可用";
        }
    }
}
