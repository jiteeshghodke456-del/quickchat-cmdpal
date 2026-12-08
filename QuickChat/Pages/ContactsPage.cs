// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using QuickChat.Commands;
using QuickChat.Contacts;
using QuickChat.WhatsApp;

namespace QuickChat.Pages;

/// <summary>The "WhatsApp contacts" page: every contact, filtered as you type.</summary>
internal sealed partial class ContactsPage : DynamicListPage
{
    private const int MaxResults = 50;

    private readonly ContactStore _store;
    private readonly WhatsAppLauncher _launcher;
    private readonly SetupPage _setupPage;
    private readonly Func<string> _countryCode;
    private string _query = string.Empty;

    public ContactsPage(ContactStore store, WhatsAppLauncher launcher, SetupPage setupPage, Func<string> countryCode)
    {
        _store = store;
        _launcher = launcher;
        _setupPage = setupPage;
        _countryCode = countryCode;
        Icon = Icons.App;
        Title = "WhatsApp contacts";
        Name = "Open";
        PlaceholderText = "Type a name or number. Enter: message · Ctrl+Shift+C: voice call · Ctrl+Shift+V: video call";
        EmptyContent = new CommandItem(setupPage)
        {
            Title = "No matching contacts",
            Subtitle = "Press Enter to see how to import your contacts",
            Icon = Icons.Help,
        };
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        _query = newSearch;
        RaiseItemsChanged();
    }

    public override IListItem[] GetItems()
    {
        var query = _query.Trim();
        var items = new List<IListItem>();

        // A typed phone number can be messaged even if it is not saved.
        if (PhoneNumber.LooksLikePhoneNumber(query) && PhoneNumber.Normalize(query, _countryCode()) is { } digits)
        {
            items.Add(ContactItems.CreateForNumber(digits, _launcher));
        }

        var contacts = _store.Contacts;
        if (contacts.Count == 0)
        {
            items.Add(new ListItem(_setupPage)
            {
                Title = "Import your contacts to get started",
                Subtitle = string.IsNullOrEmpty(_store.LastError) ? "No contacts found yet" : _store.LastError,
                Icon = Icons.Help,
            });
            return items.ToArray();
        }

        var matches = query.Length == 0 ? contacts.Take(MaxResults) : _store.Search(query, MaxResults);
        items.AddRange(matches.Select(c => ContactItems.Create(c, _launcher)));
        return items.ToArray();
    }
}
