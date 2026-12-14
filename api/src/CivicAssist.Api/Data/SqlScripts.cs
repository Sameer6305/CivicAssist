using System.Reflection;

namespace CivicAssist.Api.Data;

/// <summary>Reads the T-SQL files in /db/procs that are embedded into this assembly.</summary>
public static class SqlScripts
{
    public static string Read(string fileName)
    {
        var resource = $"Sql.{fileName}";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Embedded SQL script '{resource}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
