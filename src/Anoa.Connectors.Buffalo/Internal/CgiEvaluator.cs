using Jint;
using Jint.Native;

namespace Anoa.Connectors.Buffalo.Internal;

/// <summary>One addCfg(name, id, value) call from a data file.</summary>
internal sealed record CfgEntry(string Script, string Name, string Id, string Value);

/// <summary>Variables and config entries produced by evaluating a page's cgi_*.js files.</summary>
internal sealed class CgiData
{
    public required IReadOnlyDictionary<string, object?> Vars { get; init; }
    public required IReadOnlyList<CfgEntry> Cfg { get; init; }
    public required IReadOnlyList<string> Errors { get; init; }

    public string? Str(string name) => Vars.TryGetValue(name, out var v) ? v switch
    {
        null => null,
        string s => s,
        double d => d.ToString(System.Globalization.CultureInfo.InvariantCulture),
        bool b => b ? "1" : "0",
        _ => v.ToString(),
    } : null;

    /// <summary>Last value set by addCfg for <paramref name="name"/> (the UI's getCfg).</summary>
    public string? CfgValue(string name) => Cfg.LastOrDefault(c => c.Name == name)?.Value;
}

/// <summary>Evaluates data files in a sandboxed Jint engine with stand-ins for global.js helpers.</summary>
internal static class CgiEvaluator
{
    private const string Prelude = """
        var __cfg = [];
        var __script = "";
        function addCfg(n, i, v) { __cfg.push({ s: __script, n: String(n), i: String(i), v: v == null ? "" : String(v) }); }
        function getCfg(n) { for (var k = __cfg.length - 1; k >= 0; k--) if (__cfg[k].n == n) return HTML2str2(__cfg[k].v); return ""; }
        function HTML2str2(s) {
          s = String(s);
          try { s = decodeURIComponent(s); } catch (e) {}
          return s.replace(/&#([0-9]+);/g, function (_, c) { return String.fromCharCode(c); });
        }
        """;

    public static CgiData Evaluate(IEnumerable<(string Name, string Source)> scripts)
    {
        var engine = new Engine(o => o
            .TimeoutInterval(TimeSpan.FromSeconds(5))
            .LimitMemory(64_000_000)
            .MaxStatements(2_000_000));
        engine.Execute(Prelude);
        var baseline = engine.Global.GetOwnPropertyKeys().Select(k => k.ToString()).ToHashSet();
        var errors = new List<string>();

        foreach (var (name, source) in scripts)
        {
            engine.SetValue("__script", name);
            try
            {
                engine.Execute(source);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                errors.Add($"cgi_{name}.js: {e.Message}");
            }
        }

        var vars = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var key in engine.Global.GetOwnPropertyKeys().Select(k => k.ToString()))
        {
            if (baseline.Contains(key)) continue;
            var value = engine.GetValue(key);
            if (value.IsUndefined() || value is Jint.Native.Function.Function) continue;
            vars[key] = ToClr(value, 0);
        }

        var cfg = new List<CfgEntry>();
        var arr = engine.GetValue("__cfg").AsArray();
        for (uint i = 0; i < arr.Length; i++)
        {
            var o = arr[i].AsObject();
            cfg.Add(new CfgEntry(o.Get("s").ToString(), o.Get("n").ToString(), o.Get("i").ToString(), o.Get("v").ToString()));
        }

        return new CgiData { Vars = vars, Cfg = cfg, Errors = errors };
    }

    private static object? ToClr(JsValue v, int depth)
    {
        if (depth > 16) return null;
        if (v.IsNull() || v.IsUndefined()) return null;
        if (v.IsString()) return v.AsString();
        if (v.IsNumber()) return v.AsNumber();
        if (v.IsBoolean()) return v.AsBoolean();
        if (v.IsArray())
        {
            var a = v.AsArray();
            var list = new List<object?>((int)a.Length);
            for (uint i = 0; i < a.Length; i++) list.Add(ToClr(a[i], depth + 1));
            return list;
        }
        if (v.IsObject())
        {
            var o = v.AsObject();
            var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var k in o.GetOwnPropertyKeys())
                dict[k.ToString()] = ToClr(o.Get(k), depth + 1);
            return dict;
        }
        return v.ToString();
    }
}
