namespace Anoa.Server;

/// <summary>Loads KEY=VALUE lines from a .env file into the process environment, without overriding variables already set.</summary>
internal static class DotEnv
{
    public static void Load(string path)
    {
        if (!File.Exists(path)) return;
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var i = line.IndexOf('=');
            if (i <= 0) continue;
            var key = line[..i].Trim();
            var value = line[(i + 1)..].Trim();
            if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0]) value = value[1..^1];
            if (Environment.GetEnvironmentVariable(key) == null) Environment.SetEnvironmentVariable(key, value);
        }
    }
}
