using EMtestovoe.Models;

namespace EMtestovoe.Services;

public class PlatformService : IPlatformService
{
    private class TrieNode
    {
        public Dictionary<char, TrieNode> Children { get; } = new();
        public HashSet<string> Platforms { get; } = [];
    }

    private TrieNode _root = new();
    private HashSet<string> _allPlatforms = [];
    private readonly Lock _swapLock = new();

    public async Task<(int LoadedCount, int SkippedCount)> LoadPlatformsAsync(Stream fileStream)
    {
        var lines = new List<string>();
        {
            using var reader = new StreamReader(fileStream);
            string? line;
            while ((line = await reader.ReadLineAsync()) is not null)
            {
                lines.Add(line);
            }
        }
        
        var newRoot = new TrieNode();
        var newAllPlatforms = new HashSet<string>(StringComparer.Ordinal);

        int loadedCount = 0, skippedCount = 0;

        foreach (var line in lines)
        {
            var parsed = ParseLine(line);
            if (parsed == null)
            {
                skippedCount++;
                continue;
            }

            var (name, locations) = parsed.Value;
            foreach (var loc in locations)
            {
                AddToTrie(newRoot, loc, name);
            }

            newAllPlatforms.Add(name);
            loadedCount++;
        }
        
        lock (_swapLock)
        {
            _root = newRoot;
            _allPlatforms = newAllPlatforms;
        }

        return (loadedCount, skippedCount);
    }

    public List<SearchResultDto> SearchPlatforms(string location)
    {
        var normalized = NormalizeLocation(location);
        if (normalized == null)
            return [];
        if (normalized == "/")
        {
            var all = _allPlatforms;
            return all
                .OrderBy(n => n, StringComparer.Ordinal)
                .Select(name => new SearchResultDto { Name = name })
                .ToList();
        }

        var platformNames = new HashSet<string>(StringComparer.Ordinal);
        var node = _root;

        foreach (var c in normalized)
        {
            if (!node.Children.TryGetValue(c, out var nextNode))
                break;
            node = nextNode;
            platformNames.UnionWith(node.Platforms);
        }

        return platformNames
            .OrderBy(n => n, StringComparer.Ordinal)
            .Select(name => new SearchResultDto { Name = name })
            .ToList();
    }

    private void AddToTrie(TrieNode root, string location, string platformName)
    {
        var node = root;
        foreach (var c in location)
        {
            if (!node.Children.TryGetValue(c, out var next))
            {
                next = new TrieNode();
                node.Children[c] = next;
            }
            node = next;
        }
        node.Platforms.Add(platformName);
    }

    internal (string Name, List<string> Locations)? ParseLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        var trimmed = line.Trim();
        var sepIndex = trimmed.IndexOf(':');
        if (sepIndex <= 0 || sepIndex >= trimmed.Length - 1)
            return null;

        var name = trimmed[..sepIndex].Trim();
        var locsRaw = trimmed[(sepIndex + 1)..];

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(locsRaw))
            return null;

        var locations = locsRaw
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => NormalizeLocation(l))
            .Where(l => l is not null)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (locations.Count == 0)
            return null;

        return (name, locations);
    }

    private static string? NormalizeLocation(string location)
    {
        if (string.IsNullOrWhiteSpace(location)) return null;
        var s = location.Trim();
        if (!s.StartsWith('/')) return null;
        
        Span<char> buffer = stackalloc char[s.Length];
        var j = 0;
        var lastSlash = false;
        foreach (var c in s)
        {
            if (c == '/')
            {
                if (!lastSlash)
                {
                    buffer[j++] = '/';
                    lastSlash = true;
                }
            }
            else
            {
                buffer[j++] = c;
                lastSlash = false;
            }
        }
        var norm = new string(buffer[..j]);
        
        if (norm.Length > 1 && norm.EndsWith('/'))
        {
            norm = norm.TrimEnd('/');
        }

        if (norm.Length == 0 || norm.Length > 255) return null;
        return norm;
    }
}