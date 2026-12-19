using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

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
