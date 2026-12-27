using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

public interface ITransactionalService
{
    Task<int> OkTaskAsync();
    Task<int> FailTaskAsync();
    Task OkVoidTaskAsync();
    Task FailVoidTaskAsync();
    ValueTask OkValueTaskAsync();
    ValueTask FailValueTaskVoidAsync();
    ValueTask<int> OkValueTaskIntAsync();
    ValueTask<int> FailValueTaskAsync();
    string SyncOk();
}
