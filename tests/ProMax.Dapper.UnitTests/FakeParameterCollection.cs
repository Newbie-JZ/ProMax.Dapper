using System.Data;
using System.Diagnostics.CodeAnalysis;
using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.UnitTests;

internal sealed class FakeParameterCollection : List<object>, IDataParameterCollection
{
    public bool IsFixedSize => false;
    public bool IsSynchronized => false;
    public object SyncRoot => this;
    public bool Contains(string parameterName) => false;
    public int IndexOf(string parameterName) => -1;
    public void RemoveAt(string parameterName) { }
    public object this[string parameterName] { get => null!; set { } }
}
