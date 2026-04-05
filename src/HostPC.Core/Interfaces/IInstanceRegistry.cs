using HostPC.Core.Models;

namespace HostPC.Core.Interfaces;

public interface IInstanceRegistry
{
    void Register(InstanceInfo instance);
    void Unregister(string instanceId);
    InstanceInfo? GetById(string instanceId);
    IReadOnlyList<InstanceInfo> GetAll();
    void Update(List<InstanceInfo> instances); // Bat buoc phai co
}
