using Edu.Dapper.Abstractions;
using Edu.Dapper.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using Shouldly;
using Testcontainers.MySql;
using Xunit;

namespace Edu.Dapper.IntegrationTests;

public class MySqlTransactionIntegrationTests
{
    [DockerFact]
    public async Task 内层保存点回滚外层提交后仅A存在()
    {
        var container = new MySqlBuilder()
            .WithImage("mysql:8.0")
            .WithDatabase("edu")
            .WithUsername("root")
            .WithPassword("test")
            .Build();
        await container.StartAsync();
        try
        {
            await using var bootstrap = new MySqlConnection(container.GetConnectionString());
            await bootstrap.OpenAsync();
            await using (var command = bootstrap.CreateCommand())
            {
                command.CommandText = "CREATE TABLE `edu_demo` (`id` INT NOT NULL PRIMARY KEY, `name` VARCHAR(32) NOT NULL)";
                await command.ExecuteNonQueryAsync();
            }

            var services = new ServiceCollection();
            services.AddEduDapper(options =>
            {
                options.ConnectionStrings.Primary = container.GetConnectionString();
                options.SlowQuery.Enabled = false;
            });
            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await using (var outer = uow.Begin())
            {
                await uow.Current.ExecuteAsync(new CommandSpec(
                    "INSERT INTO `edu_demo` (`id`, `name`) VALUES (1, 'A')"));
                await using (var inner = uow.Begin())
                {
                    await uow.Current.ExecuteAsync(new CommandSpec(
                        "INSERT INTO `edu_demo` (`id`, `name`) VALUES (2, 'B')"));
                    await inner.RollbackAsync();
                }
                await outer.CommitAsync();
            }

            await using var verify = bootstrap.CreateCommand();
            verify.CommandText = "SELECT COUNT(*) FROM `edu_demo` WHERE `id` = 1";
            (await verify.ExecuteScalarAsync()).ShouldBe(1L);
            verify.CommandText = "SELECT COUNT(*) FROM `edu_demo` WHERE `id` = 2";
            (await verify.ExecuteScalarAsync()).ShouldBe(0L);
        }
        finally
        {
            await container.DisposeAsync();
        }
    }
}
