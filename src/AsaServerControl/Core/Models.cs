using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AsaServerControl.Core;

public sealed class Profile
{
    public string Host { get; set; } = RconTarget.DefaultHost;
    public int Port { get; set; } = 27020;
    public bool RememberPassword { get; set; } = true;
    // DPAPI ciphertext only; the cleartext password is never a Profile property.
    public string ProtectedRconPassword { get; set; } = "";
    public string ExePath { get; set; } = "";
    public string Arguments { get; set; } = "";
    public int SaveDelaySeconds { get; set; } = 15;
    public bool OverrideMods { get; set; }
    public List<ModEntry> Mods { get; set; } = [];
    public List<string> Favorites { get; set; } = ["SaveWorld", "ListPlayers", "GetGameLog", "GetChat"];
}
public sealed record ModEntry(string Id, string Name = "", string Website = "");
public sealed record PlayerEntry(string Name, string Id);
public static partial class AsaRules
{
    public const string PreviousMods = "929420,931874,939604,930494,935408,928793,940022,928621,927131,949521,1001067,927091,933975";
    // Preserve the exact ordered ID list, not earlier unverified name mappings.
    public static List<string> ParseIds(string text)
    {
        var tokens = Regex.Split(text.Trim(), @"[\s,;]+").Where(t => t.Length > 0);
        var list = new List<string>();
        foreach (var token in tokens)
        {
            if (!int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value <= 0)
                throw new ArgumentException($"Invalid CurseForge project ID: {token}");
            string id = value.ToString(CultureInfo.InvariantCulture);
            if (!list.Contains(id)) list.Add(id);
        }
        return list;
    }
    public static bool ValidEos(string id) => Regex.IsMatch(id, @"\A[A-Za-z0-9]{32}\z");
    public static List<PlayerEntry> ParsePlayers(string raw)
    {
        var result = new List<PlayerEntry>();
        foreach (var line in raw.Split('\n'))
        {
            // ASA typically reports "1. Display Name, EOSID". Match the final ID
            // so player names with commas do not break the parser.
            var m = Regex.Match(line.Trim(), @"^\s*\d+\.\s*(.*?)\s*,\s*([A-Za-z0-9]{32})\s*$");
            if (m.Success && !result.Any(p => p.Id.Equals(m.Groups[2].Value, StringComparison.OrdinalIgnoreCase)))
                result.Add(new PlayerEntry(m.Groups[1].Value, m.Groups[2].Value));
        }
        return result;
    }

    // ASA can return a rolling chat buffer rather than only newly arrived lines.
    public static List<string> NewChatLines(IReadOnlyList<string> previous, IReadOnlyList<string> current)
    {
        int overlap = Math.Min(previous.Count, current.Count);
        for (; overlap > 0; overlap--)
        {
            bool equal = true;
            for (int i = 0; i < overlap; i++)
                if (previous[previous.Count - overlap + i] != current[i]) { equal = false; break; }
            if (equal) break;
        }
        return current.Skip(overlap).ToList();
    }

    public static string ChatText(string value)
    {
        value = value.Trim();
        if (string.IsNullOrWhiteSpace(value) || value.Length > 500 || value.Any(char.IsControl))
            throw new ArgumentException("Enter a single-line message of 1–500 characters.");
        return value;
    }

    public static bool ContainsPasswordArgument(string arguments) =>
        Regex.IsMatch(arguments, @"(?i)(ServerAdminPassword|ServerPassword|RCONPassword)\s*=");
    public static string BuildLaunchArguments(string arguments, bool useMods, IEnumerable<string> ids)
    {
        if (string.IsNullOrWhiteSpace(arguments)) throw new ArgumentException("Enter the actual server launch arguments in Settings.");
        if (arguments.Contains('\0') || arguments.Contains('\r') || arguments.Contains('\n'))
            throw new ArgumentException("Launch arguments must be a single line.");
        if (ContainsPasswordArgument(arguments))
            throw new ArgumentException("Keep passwords in GameUserSettings.ini, not the saved launch arguments.");
        if (!useMods) return arguments.Trim();
        // Respect quoted parameters and never rewrite a -mods-looking substring
        // inside another argument (e.g. a quoted session name).
        var tokens = LaunchTokens(arguments);
        var retained = new List<string>();
        foreach (string token in tokens)
        {
            string logical = token.Replace("\"", "");
            if (logical.Equals("-mods", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Remove unsupported -mods syntax from the base arguments first.");
            if (!logical.StartsWith("-mods=", StringComparison.OrdinalIgnoreCase)) retained.Add(token);
        }
        var ordered = ParseIds(string.Join(",", ids));
        if (ordered.Count > 0) retained.Add("-mods=" + string.Join(",", ordered));
        return string.Join(" ", retained);
    }

    public static List<string> ImportModIds(string arguments)
    {
        var lists = LaunchTokens(arguments).Select(t => t.Replace("\"", ""))
            .Where(t => t.StartsWith("-mods=", StringComparison.OrdinalIgnoreCase))
            .Select(t => t[6..]).ToList();
        if (lists.Count == 0) throw new ArgumentException("No -mods= argument found in Settings.");
        return ParseIds(string.Join(",", lists));
    }

    private static List<string> LaunchTokens(string arguments)
    {
        var result = new List<string>();
        int i = 0;
        while (i < arguments.Length)
        {
            while (i < arguments.Length && char.IsWhiteSpace(arguments[i])) i++;
            if (i == arguments.Length) break;
            int start = i;
            bool quoted = false;
            int backslashes = 0;
            while (i < arguments.Length)
            {
                char c = arguments[i];
                if (!quoted && char.IsWhiteSpace(c)) break;
                if (c == '"' && backslashes % 2 == 0) quoted = !quoted;
                backslashes = c == '\\' ? backslashes + 1 : 0;
                i++;
            }
            if (quoted) throw new ArgumentException("Unbalanced quotes in launch arguments.");
            result.Add(arguments[start..i]);
        }
        return result;
    }

    // RCON has no uniform success code. Stop the lifecycle on recognizable errors.
    public static bool CommandRejected(string reply) =>
        Regex.IsMatch(reply, @"(?im)^\s*(unknown command|unrecognized command|invalid command|not authorized|not allowed|permission denied|error\s*:)");
}

public static class ProfileStore
{
    private static string LocalAppData
    {
        get
        {
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(folder)) throw new IOException("Windows LocalAppData could not be located.");
            return folder;
        }
    }
    public static string FolderPath => Path.Combine(LocalAppData, "ASARCON");
    public static string PathName => Path.Combine(FolderPath, "profile.json");
    public static string LegacyPathName => Path.Combine(LocalAppData, "ASA Server Control", "profile.json");

    public static Profile Load(out string? sourcePath)
    {
        // New profile always wins. Migrate the prior version only if no new
        // profile exists; the old file is left untouched.
        sourcePath = File.Exists(PathName) ? PathName : File.Exists(LegacyPathName) ? LegacyPathName : null;
        return sourcePath is null ? new Profile() : LoadFrom(sourcePath);
    }
    public static Profile LoadFrom(string path) =>
        JsonSerializer.Deserialize<Profile>(File.ReadAllText(path))
        ?? throw new IOException("The profile file is empty or invalid.");

    public static void Save(Profile p) => SaveTo(PathName, p);
    public static void SaveTo(string path, Profile p)
    {
        if (!RconTarget.TryNormalizeHost(p.Host, out _) || p.Port is < 1 or > 65535)
            throw new ArgumentException("Invalid RCON target in the profile.");
        if (AsaRules.ContainsPasswordArgument(p.Arguments ?? ""))
            throw new ArgumentException("Keep passwords in GameUserSettings.ini, not in saved launch arguments.");
        if (!p.RememberPassword && !string.IsNullOrEmpty(p.ProtectedRconPassword))
            throw new ArgumentException("Password retention is disabled.");
        string directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        string tmp = Path.Combine(directory, $".profile-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(p, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, path, true);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
}
