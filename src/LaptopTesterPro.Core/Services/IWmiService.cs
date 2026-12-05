using System.Collections.Generic;
using System.Threading.Tasks;

namespace LaptopTesterPro.Core.Services;

public interface IWmiService
{
    /// <summary>
    /// Executes a WMI query and returns the results as a list of dictionaries.
    /// Each dictionary represents a WMI object, with property names as keys.
    /// </summary>
    Task<List<Dictionary<string, object?>>> QueryAsync(string query);

    /// <summary>
    /// Executes a WMI query in a specific namespace (e.g., "root\WMI").
    /// Default namespace is "root\CIMV2".
    /// </summary>
    Task<List<Dictionary<string, object?>>> QueryAsync(string query, string scope);
}
