// Copyright (c) QuickChat contributors. Licensed under the MIT license.

namespace QuickChat.Contacts;

internal static class ContactBuilder
{
    /// <summary>Normalizes, de-duplicates and orders numbers: mobile numbers first, then the rest in file order.</summary>
    public static List<ContactNumber> BuildNumbers(IEnumerable<(string Raw, string Label)> phones, string defaultCountryCode)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<ContactNumber>();

        foreach (var (raw, label) in phones)
        {
            var digits = PhoneNumber.Normalize(raw, defaultCountryCode);
            if (digits is null || !seen.Add(digits))
            {
                continue;
            }

            result.Add(new ContactNumber(raw.Trim(), digits, label));
        }

        // Stable sort: mobile numbers are the ones most likely to be on WhatsApp.
        return result
            .Select((n, i) => (n, i))
            .OrderBy(t => t.n.Label.Equals("Mobile", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(t => t.i)
            .Select(t => t.n)
            .ToList();
    }
}
