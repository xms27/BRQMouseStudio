namespace BRQFileSentinel.Core;

public static class PathPolicy
{
    public static bool IsExcluded(string candidate, IEnumerable<string> exclusions)
    {
        string full;
        try { full = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
        catch { return true; }
        foreach (string exclusion in exclusions)
        {
            try
            {
                string rule = Path.GetFullPath(Environment.ExpandEnvironmentVariables(exclusion.Trim())).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (full.Equals(rule, StringComparison.OrdinalIgnoreCase) || full.StartsWith(rule + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || full.StartsWith(rule + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
        }
        return false;
    }

    public static bool IsWithin(string candidate, string root)
    {
        try
        {
            var full = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var parent = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full.Equals(parent, StringComparison.OrdinalIgnoreCase) || full.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || full.StartsWith(parent + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
}
