// Copyright (c) QuickChat contributors. Licensed under the MIT license.

namespace QuickChat.Contacts;

/// <summary>One phone number of a contact.</summary>
/// <param name="Raw">The number exactly as it appeared in the imported file.</param>
/// <param name="Digits">International number, digits only, no leading "+" (for example 919876543210). This is what WhatsApp links need.</param>
/// <param name="Label">Label such as "Mobile" or "Work"; may be empty.</param>
public sealed record ContactNumber(string Raw, string Digits, string Label)
{
    /// <summary>Gets the number for display, for example "+91 98765 43210" as imported, or "+919876543210".</summary>
    public string Display => Raw.TrimStart().StartsWith('+') ? Raw.Trim() : "+" + Digits;
}

/// <summary>A person with at least one usable phone number.</summary>
public sealed class Contact
{
    public Contact(string name, IReadOnlyList<ContactNumber> numbers)
    {
        Name = name;
        Numbers = numbers;
        SearchName = ContactSearch.Normalize(name);
        Words = SearchName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    public string Name { get; }

    public IReadOnlyList<ContactNumber> Numbers { get; }

    /// <summary>Gets the first number, which the default "Message" action uses.</summary>
    public ContactNumber Primary => Numbers[0];

    internal string SearchName { get; }

    internal string[] Words { get; }

    public override string ToString() => $"{Name} ({string.Join(", ", Numbers.Select(n => n.Digits))})";
}
