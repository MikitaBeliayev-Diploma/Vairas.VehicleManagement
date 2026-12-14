namespace Vairas.VehicleManagement.Business.Interfaces;

public interface ICategoryCatalogue
{
    string Version { get; }

    bool Contains(string code);
}
