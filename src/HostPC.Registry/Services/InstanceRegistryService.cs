using System.Collections.Concurrent;
using HostPC.Core.Interfaces;
using HostPC.Core.Logging;
using HostPC.Core.Models;

namespace HostPC.Registry.Services;

public class InstanceRegistryService : IInstanceRegistry
{
    private readonly ConcurrentDictionary<string, InstanceInfo> _instances = new();
    private readonly object _lock = new();

    public void Register(InstanceInfo instance)
    {
        _instances[instance.InstanceId] = instance;
    }

    public void Unregister(string instanceId)
    {
        _instances.TryRemove(instanceId, out _);
    }

    public InstanceInfo? GetById(string instanceId)
    {
        _instances.TryGetValue(instanceId, out var instance);
        return instance;
    }

    public IReadOnlyList<InstanceInfo> GetAll()
    {
        return _instances.Values.ToList().AsReadOnly();
    }

    public void Update(List<InstanceInfo> instances)
    {
        lock (_lock)
        {
            _instances.Clear();
            foreach (var inst in instances)
            {
                _instances[inst.InstanceId] = inst;
            }
        }
    }
}
