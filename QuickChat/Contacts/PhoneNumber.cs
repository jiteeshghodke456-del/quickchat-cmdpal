// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using System.Text;

namespace QuickChat.Contacts;

/// <summary>Turns phone numbers as people type them into the international digits WhatsApp expects.</summary>
public static class PhoneNumber
{
    /// <summary>
    /// Normalizes a phone number to international digits without "+".
    /// "+91 98765-43210" becomes "919876543210"; with country code 91, "098765 43210" and "98765 43210" do too.
    /// Returns null when the text does not look like a phone number.
    /// </summary>
    /// <param name="raw">The number as written.</param>
    /// <param name="defaultCountryCode">Digits of the country code to add to local numbers, for example "91". May be empty.</param>
    public static string? Normalize(string? raw, string defaultCountryCode)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var text = raw.Trim();

        // Drop extensions such as "x123", "ext. 12" or ";12" (everything from the first letter or separator).
        var ext = -1;
        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsLetter(text[i]) || text[i] is ';' or ',')
            {
                ext = i;
                break;
            }
        }

        if (ext == 0)
        {
            return null;
        }

        if (ext > 0)
        {
            text = text[..ext];
        }

        var hasPlus = text.StartsWith('+');
        var digits = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c is >= '0' and <= '9')
            {
                digits.Append(c);
            }
            else if (c is >= '०' and <= '९')
            {
                // Devanagari digits ० to ९
                digits.Append((char)('0' + (c - '०')));
            }
        }

        var d = digits.ToString();
        var cc = new string((defaultCountryCode ?? string.Empty).Where(char.IsAsciiDigit).ToArray());

        if (hasPlus)
        {
            return IsPlausible(d) ? d : null;
        }

        if (d.StartsWith("00", StringComparison.Ordinal))
        {
            // International prefix 00 used in India, Europe and elsewhere.
            d = d[2..];
            return IsPlausible(d) ? d : null;
        }

        if (cc.Length > 0)
        {
            if (d.StartsWith('0'))
            {
                // National trunk prefix, for example 098765 43210.
                d = cc + d.TrimStart('0');
            }
            else if (d.Length == LocalLength(cc))
            {
                d = cc + d;
            }
            else if (d.Length < 8)
            {
                return null;
            }
        }

        return IsPlausible(d) ? d : null;
    }

    /// <summary>Returns true when the query is mostly a phone number (at least 7 digits, only digits and separators).</summary>
    public static bool LooksLikePhoneNumber(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return false;
        }

        var digitCount = 0;
        foreach (var c in query.Trim())
        {
            if (char.IsAsciiDigit(c))
            {
                digitCount++;
            }
            else if (c is not ('+' or ' ' or '-' or '(' or ')' or '.'))
            {
                return false;
            }
        }

        return digitCount >= 7;
    }

    /// <summary>Gets only the ASCII digits of a string.</summary>
    public static string DigitsOnly(string text) => new(text.Where(char.IsAsciiDigit).ToArray());

    // E.164 numbers have at most 15 digits; real mobile numbers have at least 8.
    private static bool IsPlausible(string d) => d.Length is >= 8 and <= 15;

    // Length of a national number without trunk prefix, for common country codes.
    // Unknown codes fall back to 10, which only matters for numbers written without any prefix.
    private static int LocalLength(string cc) => cc switch
    {
        "91" => 10, // India
        "1" => 10, // US, Canada
        "44" => 10, // UK
        "92" => 10, // Pakistan
        "880" => 10, // Bangladesh
        "977" => 10, // Nepal
        "94" => 9, // Sri Lanka
        "971" => 9, // UAE
        "966" => 9, // Saudi Arabia
        "61" => 9, // Australia
        "49" => 11, // Germany (mobile)
        "33" => 9, // France
        "65" => 8, // Singapore
        _ => 10,
    };
}
