// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using System.Text;

namespace QuickChat.Contacts;

/// <summary>
/// Reads .vcf files (vCard 2.1, 3.0 and 4.0), as exported by Android, iPhone, Google Contacts and Outlook.
/// </summary>
public static class VCardParser
{
    public static List<Contact> Parse(string text, string defaultCountryCode)
    {
        var contacts = new List<Contact>();
        Card? card = null;

        foreach (var line in UnfoldLines(text))
        {
            if (line.Length == 0)
            {
                continue;
            }

            var colon = FindValueColon(line);
            if (colon < 0)
            {
                continue;
            }

            var head = line[..colon];
            var value = line[(colon + 1)..];
            var parts = head.Split(';');
            var name = parts[0];
            var dot = name.LastIndexOf('.');
            if (dot >= 0)
            {
                // Grouped property such as "item1.TEL".
                name = name[(dot + 1)..];
            }

            name = name.ToUpperInvariant();
            var parameters = parts.Skip(1).ToArray();

            if (name == "BEGIN" && value.Trim().Equals("VCARD", StringComparison.OrdinalIgnoreCase))
            {
                card = new Card();
                continue;
            }

            if (card is null)
            {
                continue;
            }

            if (name == "END")
            {
                var contact = card.ToContact(defaultCountryCode);
                if (contact is not null)
                {
                    contacts.Add(contact);
                }

                card = null;
                continue;
            }

            value = DecodeValue(value, parameters);

            switch (name)
            {
                case "FN":
                    card.FullName = Unescape(value).Trim();
                    break;
                case "N":
                    card.StructuredName = SplitStructured(value);
                    break;
                case "NICKNAME":
                    card.Nickname ??= Unescape(value).Split(',')[0].Trim();
                    break;
                case "ORG":
                    card.Organization ??= SplitStructured(value).FirstOrDefault()?.Trim();
                    break;
                case "TEL":
                    var tel = Unescape(value).Trim();
                    if (tel.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
                    {
                        // vCard 4.0 URI form: TEL;VALUE=uri:tel:+91-90000-11111
                        tel = tel[4..];
                    }

                    card.Phones.Add((tel, TelLabel(parameters)));
                    break;
            }
        }

        return contacts;
    }

    /// <summary>Joins folded lines (RFC 6350) and quoted-printable soft line breaks (vCard 2.1).</summary>
    internal static IEnumerable<string> UnfoldLines(string text)
    {
        var raw = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var current = new StringBuilder();
        var haveCurrent = false;

        for (var i = 0; i < raw.Length; i++)
        {
            var line = raw[i];

            if (haveCurrent && line.Length > 0 && (line[0] == ' ' || line[0] == '\t'))
            {
                current.Append(line, 1, line.Length - 1);
                continue;
            }

            if (haveCurrent)
            {
                yield return current.ToString();
                current.Clear();
            }

            current.Append(line);
            haveCurrent = true;

            // Quoted-printable soft line break: the value continues on the next line.
            while (line.EndsWith('=') && IsQuotedPrintable(current.ToString()) && i + 1 < raw.Length)
            {
                current.Length--; // drop the "="
                line = raw[++i];
                current.Append(line.TrimStart());
            }
        }

        if (haveCurrent)
        {
            yield return current.ToString();
        }
    }

    private static bool IsQuotedPrintable(string line)
    {
        var colon = FindValueColon(line);
        var head = colon >= 0 ? line[..colon] : line;
        return head.Contains("QUOTED-PRINTABLE", StringComparison.OrdinalIgnoreCase);
    }

    // The value starts after the first colon that is not inside a quoted parameter.
    private static int FindValueColon(string line)
    {
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (line[i] == ':' && !inQuotes)
            {
                return i;
            }
        }

        return -1;
    }

    private static string DecodeValue(string value, string[] parameters)
    {
        var qp = parameters.Any(p => p.Contains("QUOTED-PRINTABLE", StringComparison.OrdinalIgnoreCase));
        if (!qp)
        {
            return value;
        }

        var bytes = new List<byte>(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '=' && i + 2 < value.Length && IsHex(value[i + 1]) && IsHex(value[i + 2]))
            {
                bytes.Add(Convert.ToByte(value.Substring(i + 1, 2), 16));
                i += 2;
            }
            else
            {
                bytes.AddRange(Encoding.UTF8.GetBytes(value[i].ToString()));
            }
        }

        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private static bool IsHex(char c) => char.IsAsciiHexDigit(c);

    private static string[] SplitStructured(string value)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 1 < value.Length)
            {
                // Keep the escape; Unescape below resolves it. An escaped ";" must not split.
                sb.Append(value[i]).Append(value[i + 1]);
                i++;
            }
            else if (value[i] == ';')
            {
                result.Add(Unescape(sb.ToString()));
                sb.Clear();
            }
            else
            {
                sb.Append(value[i]);
            }
        }

        result.Add(Unescape(sb.ToString()));
        return result.ToArray();
    }

    private static string Unescape(string value) => value
        .Replace("\\n", " ", StringComparison.OrdinalIgnoreCase)
        .Replace("\\,", ",")
        .Replace("\\;", ";")
        .Replace("\\\\", "\\");

    private static string TelLabel(string[] parameters)
    {
        var types = new List<string>();
        foreach (var p in parameters)
        {
            var eq = p.IndexOf('=');
            var key = eq >= 0 ? p[..eq] : "TYPE";
            if (!key.Equals("TYPE", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var values = eq >= 0 ? p[(eq + 1)..] : p;
            types.AddRange(values.Trim('"').Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim().ToUpperInvariant()));
        }

        if (types.Contains("CELL") || types.Contains("MOBILE") || types.Contains("IPHONE"))
        {
            return "Mobile";
        }

        if (types.Contains("WORK"))
        {
            return "Work";
        }

        if (types.Contains("HOME"))
        {
            return "Home";
        }

        if (types.Contains("MAIN") || types.Contains("PREF"))
        {
            return "Main";
        }

        return string.Empty;
    }

    private sealed class Card
    {
        public string? FullName { get; set; }

        public string[]? StructuredName { get; set; }

        public string? Nickname { get; set; }

        public string? Organization { get; set; }

        public List<(string Raw, string Label)> Phones { get; } = [];

        public Contact? ToContact(string defaultCountryCode)
        {
            var name = FullName;
            if (string.IsNullOrWhiteSpace(name) && StructuredName is { } n)
            {
                // N = Family;Given;Additional;Prefix;Suffix
                string?[] ordered = [At(n, 3), At(n, 1), At(n, 2), At(n, 0), At(n, 4)];
                name = string.Join(' ', ordered.Where(s => !string.IsNullOrWhiteSpace(s)));
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = Nickname;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = Organization;
            }

            var numbers = ContactBuilder.BuildNumbers(Phones, defaultCountryCode);
            if (numbers.Count == 0)
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = numbers[0].Display;
            }

            return new Contact(name.Trim(), numbers);
        }

        private static string? At(string[] parts, int index) => index < parts.Length ? parts[index] : null;
    }
}
