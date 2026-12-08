// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using System.Text;

namespace QuickChat.Contacts;

/// <summary>
/// Loads contacts from .vcf and .csv files and keeps them in memory.
/// Files are re-read automatically when they change on disk, so exporting a fresh
/// contacts file over the old one is enough to update the list.
/// </summary>
public sealed class ContactStore
{
    private readonly Lock _lock = new();
    private readonly Func<IReadOnlyList<string>> _sources;
    private readonly Func<string> _countryCode;
    private IReadOnlyList<Contact> _contacts = [];
    private string _signature = string.Empty;
    private DateTime _lastCheckUtc = DateTime.MinValue;
    private (string Query, int Max, List<Contact> Results)? _lastSearch;

    /// <param name="sources">Files or folders to read. Folders are scanned (not recursively) for .vcf and .csv files.</param>
    /// <param name="countryCode">Country code added to numbers written without one.</param>
    public ContactStore(Func<IReadOnlyList<string>> sources, Func<string> countryCode)
    {
        _sources = sources;
        _countryCode = countryCode;
    }

    /// <summary>Gets a short description of the last problem, such as a missing file. Empty when everything loaded.</summary>
    public string LastError { get; private set; } = string.Empty;

    /// <summary>Gets the files the contacts were read from.</summary>
    public IReadOnlyList<string> LoadedFiles { get; private set; } = [];

    /// <summary>Gets all contacts, reloading first if the files changed (checked at most every 2 seconds).</summary>
    public IReadOnlyList<Contact> Contacts
    {
        get
        {
            EnsureFresh();
            return _contacts;
        }
    }

    /// <summary>Forces the next access to re-check the files, for example after the settings change.</summary>
    public void Invalidate()
    {
        lock (_lock)
        {
            _signature = string.Empty;
            _lastCheckUtc = DateTime.MinValue;
            _lastSearch = null;
        }
    }

    /// <summary>Searches by name or number. Results for the same query are cached, because several result slots ask at once.</summary>
    public List<Contact> Search(string query, int max)
    {
        var contacts = Contacts;
        lock (_lock)
        {
            if (_lastSearch is { } last && last.Query == query && last.Max >= max)
            {
                return last.Results.Take(max).ToList();
            }
        }

        var results = ContactSearch.Search(contacts, query, max);
        lock (_lock)
        {
            _lastSearch = (query, max, results);
        }

        return results;
    }

    private void EnsureFresh()
    {
        lock (_lock)
        {
            var now = DateTime.UtcNow;
            if (now - _lastCheckUtc < TimeSpan.FromSeconds(2) && _signature.Length > 0)
            {
                return;
            }

            _lastCheckUtc = now;

            var files = ResolveFiles(_sources(), out var missing);
            var country = _countryCode();
            var signature = country + "|" + string.Join("|", files.Select(f =>
            {
                var info = new FileInfo(f);
                return $"{f}:{info.Length}:{info.LastWriteTimeUtc.Ticks}";
            }));

            if (signature == _signature)
            {
                return;
            }

            var all = new List<Contact>();
            var errors = new List<string>(missing.Select(m => $"Not found: {m}"));
            foreach (var file in files)
            {
                try
                {
                    all.AddRange(LoadFile(file, country));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
                {
                    errors.Add($"Could not read {Path.GetFileName(file)}: {ex.Message}");
                }
            }

            _contacts = Deduplicate(all);
            LoadedFiles = files;
            LastError = string.Join(Environment.NewLine, errors);
            _signature = signature;
            _lastSearch = null;
        }
    }

    public static IReadOnlyList<Contact> LoadFile(string path, string countryCode)
    {
        var text = ReadText(path);
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".vcf" or ".vcard" => VCardParser.Parse(text, countryCode),
            ".csv" => CsvContactParser.Parse(text, countryCode),
            _ => [],
        };
    }

    internal static List<string> ResolveFiles(IReadOnlyList<string> sources, out List<string> missing)
    {
        missing = [];
        var files = new List<string>();
        foreach (var source in sources)
        {
            var path = Environment.ExpandEnvironmentVariables(source.Trim().Trim('"'));
            if (path.Length == 0)
            {
                continue;
            }

            if (Directory.Exists(path))
            {
                files.AddRange(Directory.EnumerateFiles(path)
                    .Where(IsContactFile)
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
            }
            else if (File.Exists(path))
            {
                files.Add(path);
            }
            else
            {
                missing.Add(path);
            }
        }

        return files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool IsContactFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".vcf" or ".vcard" or ".csv";
    }

    // Exports often overlap (phone + Google). Merge contacts with the same name and a shared number.
    private static List<Contact> Deduplicate(List<Contact> contacts)
    {
        var byKey = new Dictionary<string, Contact>(StringComparer.Ordinal);
        var result = new List<Contact>();
        foreach (var c in contacts)
        {
            var key = c.SearchName + "|" + c.Primary.Digits;
            if (byKey.TryGetValue(key, out var existing))
            {
                var merged = existing.Numbers
                    .Concat(c.Numbers.Where(n => existing.Numbers.All(e => e.Digits != n.Digits)))
                    .ToList();
                var replacement = new Contact(existing.Name, merged);
                byKey[key] = replacement;
                result[result.IndexOf(existing)] = replacement;
                continue;
            }

            byKey[key] = c;
            result.Add(c);
        }

        return result.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static string ReadText(string path)
    {
        // Detects UTF-8/UTF-16 byte order marks; files without one are read as UTF-8.
        using var reader = new StreamReader(path, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
