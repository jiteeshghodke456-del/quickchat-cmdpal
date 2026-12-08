// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using System.Globalization;
using System.Text;

namespace QuickChat.Contacts;

/// <summary>Ranks contacts against what the user typed.</summary>
public static class ContactSearch
{
    /// <summary>Lower-cases, removes accents and collapses spaces so "José  Kumar" matches "jose kumar".</summary>
    public static string Normalize(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        var lastWasSpace = true;
        foreach (var c in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark && c < 'ऀ')
            {
                // Strip Latin accents, but keep Indic vowel signs (they change the word).
                continue;
            }

            if (char.IsWhiteSpace(c) || c is '.' or ',' or '-' or '_' or '(' or ')')
            {
                if (!lastWasSpace)
                {
                    sb.Append(' ');
                    lastWasSpace = true;
                }

                continue;
            }

            sb.Append(char.ToLowerInvariant(c));
            lastWasSpace = false;
        }

        return sb.ToString().TrimEnd().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Scores how well a contact matches the query; 0 means no match.</summary>
    public static int Score(Contact contact, string normalizedQuery, string queryDigits)
    {
        if (normalizedQuery.Length == 0)
        {
            return 0;
        }

        var name = contact.SearchName;
        if (name == normalizedQuery)
        {
            return 100;
        }

        if (name.StartsWith(normalizedQuery, StringComparison.Ordinal))
        {
            return 90;
        }

        var queryWords = normalizedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (queryWords.Length == 1 && contact.Words.Any(w => w.StartsWith(normalizedQuery, StringComparison.Ordinal)))
        {
            return 80;
        }

        // "rah ku" matches "Rahul Kumar": every typed word starts some word of the name.
        if (queryWords.Length > 1 && queryWords.All(q => contact.Words.Any(w => w.StartsWith(q, StringComparison.Ordinal))))
        {
            return 70;
        }

        if (normalizedQuery.Length >= 3 && name.Contains(normalizedQuery, StringComparison.Ordinal))
        {
            return 50;
        }

        // Initials: "rk" matches "Rahul Kumar".
        if (queryWords.Length == 1 && normalizedQuery.Length >= 2 && normalizedQuery.Length == contact.Words.Length
            && contact.Words.Select(w => w[0]).SequenceEqual(normalizedQuery))
        {
            return 40;
        }

        if (queryDigits.Length >= 4 && contact.Numbers.Any(n => n.Digits.Contains(queryDigits, StringComparison.Ordinal)))
        {
            return 35;
        }

        return 0;
    }

    /// <summary>Returns the best matches, best first. Ties go to shorter names, then alphabetical order.</summary>
    public static List<Contact> Search(IReadOnlyList<Contact> contacts, string query, int max)
    {
        var normalized = Normalize(query ?? string.Empty);
        if (normalized.Length == 0 || max <= 0)
        {
            return [];
        }

        var digits = PhoneNumber.DigitsOnly(query ?? string.Empty);

        return contacts
            .Select(c => (Contact: c, Score: Score(c, normalized, digits)))
            .Where(t => t.Score > 0)
            .OrderByDescending(t => t.Score)
            .ThenBy(t => t.Contact.Name.Length)
            .ThenBy(t => t.Contact.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(max)
            .Select(t => t.Contact)
            .ToList();
    }
}
