// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using QuickChat.Commands;
using QuickChat.Contacts;
using QuickChat.Pages;
using QuickChat.WhatsApp;

namespace QuickChat;

public partial class QuickChatCommandsProvider : CommandProvider
{
    private readonly SettingsManager _settings = new();
    private readonly ContactStore _store;
    private readonly ICommandItem[] _commands;
    private readonly IFallbackCommandItem[] _fallbacks;

    public QuickChatCommandsProvider()
    {
        Id = "QuickChat";
        DisplayName = "QuickChat for WhatsApp";
        Icon = Icons.App;
        Settings = _settings.Settings;

        _store = new ContactStore(() => _settings.ContactSources, () => _settings.CountryCode);
        _settings.Changed += (_, _) => _store.Invalidate();

        var launcher = new WhatsAppLauncher(_settings);
        var setupPage = new SetupPage(_store, _settings);
        var contactsPage = new ContactsPage(_store, launcher, setupPage, () => _settings.CountryCode);

        _commands =
        [
            new CommandItem(contactsPage)
            {
                Title = "WhatsApp contacts",
                Subtitle = "Search your contacts, then message or call them on WhatsApp",
                Icon = Icons.App,
                MoreCommands =
                [
                    new CommandContextItem(setupPage) { Title = "Set up QuickChat", Icon = Icons.Help },
                    new CommandContextItem(_settings.Settings.SettingsPage) { Title = "QuickChat settings", Icon = Icons.Settings },
                ],
            },
        ];

        _fallbacks = Enumerable.Range(0, SettingsManager.MaxMainSearchResults)
            .Select(slot => (IFallbackCommandItem)new ContactFallbackItem(slot, _store, launcher, _settings))
            .ToArray();

        // Read the contact files in the background so the first search is instant.
        _ = Task.Run(() => _store.Contacts.Count);
    }

    public override ICommandItem[] TopLevelCommands() => _commands;

    public override IFallbackCommandItem[] FallbackCommands() => _fallbacks;
}
