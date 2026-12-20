using SkyCD.SDK.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Models;
using SkyCD.Plugin.Ai.Acp.Models;
using System.Collections;
using System.Linq.Expressions;

namespace SkyCD.Plugin.Ai.Acp.Tests;

internal sealed class FakeSettingsStorage : IPluginDatabaseService
{
    public List<string> OpenedCollections { get; } = [];
    public FakeCollection Collection { get; } = new("acp-description-settings");

    public FakeCollection RegistryCache { get; } = new("acp-registry-cache");

    public IPluginCollection<TRecord, TId> GetCollection<TRecord, TId>(string name) where TRecord : class, IModel<TId> where TId : notnull
    {
        OpenedCollections.Add(name);
        return (IPluginCollection<TRecord, TId>)(object)(name == RegistryCache.Name ? RegistryCache : Collection);
    }

    public IPluginSettingsCollection<TSettings, TId> GetSettingsCollection<TSettings, TId>() where TSettings : class, IModel<TId>, new() where TId : notnull => throw new NotSupportedException();

    public IPluginTemporaryCollection<TRecord, TId> CreateTemporaryCollection<TRecord, TId>(string name) where TRecord : class, IModel<TId> where TId : notnull =>
        throw new NotSupportedException("The description settings live in a durable collection.");
}

internal sealed class FakeCollection(string name) : IPluginCollection<AcpStoredRecord, string>
{
    private readonly Dictionary<string, AcpStoredRecord> records = new(StringComparer.Ordinal);
    private readonly object gate = new();
    private int activeUpserts;
    private int maxConcurrentUpserts;

    public string Name { get; } = name;
    public Func<string, AcpStoredRecord?>? OnGet { get; set; }
    public Action? OnUpsert { get; set; }
    public int MaxConcurrentUpserts => Volatile.Read(ref maxConcurrentUpserts);

    public AcpStoredRecord? FindById(string id)
    {
        if (OnGet is not null) return OnGet(id);
        lock (gate) return records.TryGetValue(id, out var record) ? record : null;
    }

    public IReadOnlyList<AcpStoredRecord> GetAll()
    {
        lock (gate) return records.Values.ToArray();
    }

    private void Upsert(string id, AcpStoredRecord value)
    {
        var active = Interlocked.Increment(ref activeUpserts);
        int observed;
        while (active > (observed = Volatile.Read(ref maxConcurrentUpserts)) &&
               Interlocked.CompareExchange(ref maxConcurrentUpserts, active, observed) != observed)
        {
        }

        try
        {
            OnUpsert?.Invoke();
            lock (gate) records[id] = value;
        }
        finally
        {
            Interlocked.Decrement(ref activeUpserts);
        }
    }

    private void Delete(string id)
    {
        lock (gate) records.Remove(id);
    }
    public event EventHandler<AcpStoredRecord>? Changed { add { } remove { } }
    public AcpStoredRecord? this[string id] { get => FindById(id); set { if (value is null) Delete(id); else Upsert(id, value); } }
    private IQueryable<AcpStoredRecord> Query => GetAll().AsQueryable();
    public Type ElementType => Query.ElementType;
    public Expression Expression => Query.Expression;
    public IQueryProvider Provider => Query.Provider;
    public bool IsReadOnly => false;
    public void Add(AcpStoredRecord item) => Upsert(item.Id, item);
    public bool Contains(AcpStoredRecord item) => Equals(FindById(item.Id), item);
    public bool Remove(AcpStoredRecord item) { if (!Contains(item)) return false; Delete(item.Id); return true; }
    public void Clear() { lock (gate) records.Clear(); }
    public IEnumerator<AcpStoredRecord> GetEnumerator() => Query.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
