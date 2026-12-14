namespace CivicAssist.Api.Infrastructure;

/// <summary>
/// Local-dev helper: finds the repo's .env file (walking up from the working directory) and loads
/// any variables not already set. In Docker there is no .env file, so this is a no-op.
/// </summary>
public static class DotEnv
{
    public static void Load()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir is not null && !File.Exists(System.IO.Path.Combine(dir.FullName, ".env")))
            dir = dir.Parent;
        if (dir is null)
            return;

        foreach (var raw in File.ReadAllLines(System.IO.Path.Combine(dir.FullName, ".env")))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            var eq = line.IndexOf('=');
            if (eq <= 0)
                continue;

            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim().Trim('"');
            if (Environment.GetEnvironmentVariable(key) is null)
                Environment.SetEnvironmentVariable(key, value);
        }
    }
}
