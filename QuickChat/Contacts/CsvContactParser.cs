// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using System.Text;

namespace QuickChat.Contacts;

/// <summary>
/// Reads contacts from CSV exports: Google Contacts (both export formats), Outlook,
/// and any simple sheet with a name column and one or more phone columns.
/// </summary>
public static class CsvContactParser
{
    private static readonly string[] FullNameHeaders = ["name", "display name", "full name", "contact name", "contact"];
    private static readonly string[] FirstNameHeaders = ["first name", "given name"];
    private static readonly string[] MiddleNameHeaders = ["middle name", "additional name"];
    private static readonly string[] LastNameHeaders = ["last name", "family name", "surname"];
    private static readonly string[] FallbackNameHeaders = ["nickname", "organization name", "organization 1 - name", "company"];

    public static List<Contact> Parse(string text, string defaultCountryCode)
    {
        var rows = ReadRows(text);
        if (rows.Count < 2)
        {
            return [];
        }

        var header = rows[0].Select(h => h.Trim().Trim('﻿').ToLowerInvariant()).ToArray();

        int Find(string[] names)
        {
            foreach (var n in names)
            {
                var i = Array.IndexOf(header, n);
                if (i >= 0)
                {
                    return i;
                }
            }

            return -1;
        }

        var fullName = Find(FullNameHeaders);
        var first = Find(FirstNameHeaders);
        var middle = Find(MiddleNameHeaders);
        var last = Find(LastNameHeaders);
        var fallbackNames = FallbackNameHeaders.Select(n => Array.IndexOf(header, n)).Where(i => i >= 0).ToArray();
        var phoneColumns = FindPhoneColumns(header);

        var contacts = new List<Contact>();
        foreach (var row in rows.Skip(1))
        {
            string Cell(int i) => i >= 0 && i < row.Length ? row[i].Trim() : string.Empty;

            var name = Cell(fullName);
            if (name.Length == 0)
            {
                name = string.Join(' ', new[] { Cell(first), Cell(middle), Cell(last) }.Where(s => s.Length > 0));
            }

            if (name.Length == 0)
            {
                // Nickname, then company: the first one that is filled in.
                name = fallbackNames.Select(Cell).FirstOrDefault(s => s.Length > 0) ?? string.Empty;
            }

            var phones = new List<(string Raw, string Label)>();
            foreach (var (valueIndex, labelIndex, headerLabel) in phoneColumns)
            {
                var label = labelIndex >= 0 ? CleanLabel(Cell(labelIndex)) : headerLabel;

                // Google puts several numbers in one cell separated by " ::: ".
                foreach (var part in Cell(valueIndex).Split(":::", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    phones.Add((part, label));
                }
            }

            var numbers = ContactBuilder.BuildNumbers(phones, defaultCountryCode);
            if (numbers.Count == 0)
            {
                continue;
            }

            contacts.Add(new Contact(name.Length > 0 ? name : numbers[0].Display, numbers));
        }

        return contacts;
    }

    private static List<(int Value, int Label, string HeaderLabel)> FindPhoneColumns(string[] header)
    {
        var result = new List<(int, int, string)>();
        for (var i = 0; i < header.Length; i++)
        {
            var h = header[i];

            // Google: "Phone 1 - Value" with "Phone 1 - Label" (new) or "Phone 1 - Type" (old).
            if (h.StartsWith("phone ", StringComparison.Ordinal) && h.EndsWith(" - value", StringComparison.Ordinal))
            {
                var prefix = h[..^" - value".Length];
                var label = Array.IndexOf(header, prefix + " - label");
                if (label < 0)
                {
                    label = Array.IndexOf(header, prefix + " - type");
                }

                result.Add((i, label, string.Empty));
                continue;
            }

            var isPhoneHeader = (h.Contains("phone", StringComparison.Ordinal) || h.Contains("mobile", StringComparison.Ordinal) || h == "number" || h == "whatsapp")
                && !h.Contains("label", StringComparison.Ordinal)
                && !h.Contains("type", StringComparison.Ordinal)
                && !h.Contains("fax", StringComparison.Ordinal)
                && !h.Contains("pager", StringComparison.Ordinal);

            if (isPhoneHeader)
            {
                result.Add((i, -1, h.Contains("mobile", StringComparison.Ordinal) ? "Mobile" : CleanLabel(h.Replace("phone", string.Empty, StringComparison.Ordinal))));
            }
        }

        return result;
    }

    private static string CleanLabel(string label)
    {
        label = label.Replace("*", string.Empty, StringComparison.Ordinal).Trim();
        if (label.Length == 0)
        {
            return string.Empty;
        }

        if (label.Contains("mobile", StringComparison.OrdinalIgnoreCase) || label.Contains("cell", StringComparison.OrdinalIgnoreCase))
        {
            return "Mobile";
        }

        return char.ToUpperInvariant(label[0]) + label[1..];
    }

    /// <summary>RFC 4180 CSV reader: quoted fields, doubled quotes and line breaks inside quotes. Also accepts ";" separated files.</summary>
    internal static List<string[]> ReadRows(string text)
    {
        var separator = DetectSeparator(text);
        var rows = new List<string[]>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == separator)
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (c is '\n' or '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                row.Add(field.ToString());
                field.Clear();
                if (row.Any(f => f.Length > 0))
                {
                    rows.Add(row.ToArray());
                }

                row.Clear();
            }
            else
            {
                field.Append(c);
            }
        }

        row.Add(field.ToString());
        if (row.Any(f => f.Length > 0))
        {
            rows.Add(row.ToArray());
        }

        return rows;
    }

    private static char DetectSeparator(string text)
    {
        var end = text.IndexOfAny(['\r', '\n']);
        var firstLine = end >= 0 ? text[..end] : text;
        return firstLine.Count(c => c == ';') > firstLine.Count(c => c == ',') ? ';' : ',';
    }
}
