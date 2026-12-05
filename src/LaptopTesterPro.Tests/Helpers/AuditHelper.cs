using System.Reflection;

namespace LaptopTesterPro.Tests.Helpers;

/// <summary>
/// Utility methods for codebase audit: assembly loading, type filtering, source scanning.
/// </summary>
public static class AuditHelper
{
    /// <summary>
    /// Get the root source directory for the LaptopTesterPro solution.
    /// Walks up from test bin output to find the src/ folder.
    /// </summary>
    public static string GetSourceRoot()
    {
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        // Walk up from bin/Debug/net8.0-windows/ to find src/
        while (dir != null && !Directory.Exists(Path.Combine(dir, "LaptopTesterPro.Core")))
        {
            dir = Directory.GetParent(dir)?.FullName;
        }
        return dir ?? throw new DirectoryNotFoundException("Could not find src/ root from test output directory");
    }

    /// <summary>
    /// Load the Core assembly via reflection.
    /// </summary>
    public static Assembly GetCoreAssembly()
    {
        return typeof(LaptopTesterPro.Core.Services.IHardwareService).Assembly;
    }

    /// <summary>
    /// Load the UI assembly via reflection (if referenced by test project).
    /// Falls back to loading from file if not directly referenced.
    /// </summary>
    public static Assembly? GetUIAssembly()
    {
        try
        {
            // Try to load from already-loaded assemblies (name is versioned: LaptopTester-v3.8.6)
            var loaded = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a =>
                {
                    var n = a.GetName().Name ?? "";
                    return n.Equals("LaptopTesterPro", StringComparison.OrdinalIgnoreCase)
                           || n.StartsWith("LaptopTester-v", StringComparison.OrdinalIgnoreCase)
                           || n.StartsWith("LaptopTesterPro", StringComparison.OrdinalIgnoreCase);
                });
            if (loaded != null) return loaded;

            // Try to load from bin directory
            var binDir = AppDomain.CurrentDomain.BaseDirectory;
            foreach (var pattern in new[] { "LaptopTester-v*.dll", "LaptopTesterPro.dll" })
            {
                var match = Directory.EnumerateFiles(binDir, pattern).FirstOrDefault();
                if (match != null)
                    return Assembly.LoadFrom(match);
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Load the Test assembly.
    /// </summary>
    public static Assembly GetTestAssembly()
    {
        return typeof(AuditHelper).Assembly;
    }

    /// <summary>
    /// Get all public, non-abstract, non-interface classes in a given namespace.
    /// </summary>
    public static List<Type> GetConcreteClasses(Assembly assembly, string namespaceName)
    {
        return assembly.GetTypes()
            .Where(t => t.IsPublic && t.IsClass && !t.IsAbstract
                        && t.Namespace != null
                        && t.Namespace.StartsWith(namespaceName, StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>
    /// Get all C# source files in a directory recursively.
    /// </summary>
    public static List<string> GetCSharpFiles(string directory)
    {
        if (!Directory.Exists(directory))
            return new List<string>();
        return Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();
    }

    /// <summary>
    /// Get all XAML source files in a directory recursively.
    /// </summary>
    public static List<string> GetXamlFiles(string directory)
    {
        if (!Directory.Exists(directory))
            return new List<string>();
        return Directory.GetFiles(directory, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();
    }

    /// <summary>
    /// Check if a type implements any interface from a given namespace.
    /// </summary>
    public static bool ImplementsInterfaceFromNamespace(Type type, string namespaceName)
    {
        return type.GetInterfaces()
            .Any(i => i.Namespace != null
                   && i.Namespace.StartsWith(namespaceName, StringComparison.Ordinal));
    }

    /// <summary>
    /// Check if a type inherits from a given base type (directly or indirectly).
    /// </summary>
    public static bool InheritsFrom(Type type, string baseTypeName)
    {
        var current = type.BaseType;
        while (current != null)
        {
            if (current.Name == baseTypeName || current.FullName?.Contains(baseTypeName) == true)
                return true;
            current = current.BaseType;
        }
        return false;
    }

    /// <summary>
    /// Check if a type has fields or properties of types from forbidden namespaces.
    /// </summary>
    public static List<string> GetForbiddenDependencies(Type type, string[] forbiddenNamespaces)
    {
        var violations = new List<string>();

        // Check fields
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (IsFromForbiddenNamespace(field.FieldType, forbiddenNamespaces))
                violations.Add($"Field '{field.Name}' of type '{field.FieldType.FullName}'");
        }

        // Check properties
        foreach (var prop in type.GetProperties(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (IsFromForbiddenNamespace(prop.PropertyType, forbiddenNamespaces))
                violations.Add($"Property '{prop.Name}' of type '{prop.PropertyType.FullName}'");
        }

        return violations;
    }

    private static bool IsFromForbiddenNamespace(Type type, string[] forbiddenNamespaces)
    {
        var ns = type.Namespace;
        if (ns == null) return false;
        return forbiddenNamespaces.Any(fn => ns.StartsWith(fn, StringComparison.Ordinal));
    }

    /// <summary>
    /// Scan source files for a regex pattern and return matches with file/line info.
    /// </summary>
    public static List<(string File, int Line, string Content)> ScanFilesForPattern(
        IEnumerable<string> files, string pattern)
    {
        var results = new List<(string, int, string)>();
        var regex = new System.Text.RegularExpressions.Regex(pattern, 
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        foreach (var file in files)
        {
            try
            {
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (regex.IsMatch(lines[i]))
                        results.Add((file, i + 1, lines[i].Trim()));
                }
            }
            catch { /* skip unreadable files */ }
        }
        return results;
    }
}
