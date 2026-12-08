// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using Microsoft.CommandPalette.Extensions.Toolkit;
using QuickChat.Contacts;
using QuickChat.WhatsApp;

namespace QuickChat.Pages;

/// <summary>
/// One result slot in Command Palette's main search. Command Palette asks every fallback item to
/// update itself as you type; slot N shows the Nth best matching contact, or hides itself
/// (empty title) when there is no Nth match.
/// </summary>
internal sealed partial class ContactFallbackItem : FallbackCommandItem
{
    private const int MinQueryLength = 2;

    private readonly int _slot;
    private readonly ContactStore _store;
    private readonly WhatsAppLauncher _launcher;
    private readonly SettingsManager _settings;
    private readonly Lock _lock = new();

    public ContactFallbackItem(int slot, ContactStore store, WhatsAppLauncher launcher, SettingsManager settings)
        : base(new NoOpCommand(), $"WhatsApp contact (match {slot + 1})", $"QuickChat.Contact.{slot + 1}")
    {
        _slot = slot;
        _store = store;
        _launcher = launcher;
        _settings = settings;
        Hide();
    }

    public override void UpdateQuery(string query)
    {
        lock (_lock)
        {
            try
            {
                Update(query?.Trim() ?? string.Empty);
            }
            catch (Exception ex)
            {
                ExtensionHost.LogMessage($"QuickChat: search failed: {ex.Message}");
                Hide();
            }
        }
    }

    private void Update(string query)
    {
        var limit = _settings.MainSearchResults;
        if (query.Length < MinQueryLength || _slot >= limit)
        {
            Hide();
            return;
        }

        var slot = _slot;

        // A typed phone number takes the first slot.
        if (PhoneNumber.LooksLikePhoneNumber(query) && PhoneNumber.Normalize(query, _settings.CountryCode) is { } digits)
        {
            if (slot == 0)
            {
                ContactItems.FillForNumber(this, digits, _launcher);
                return;
            }

            slot--;
        }

        var matches = _store.Search(query, limit);
        if (slot < matches.Count)
        {
            ContactItems.Fill(this, matches[slot], _launcher);
        }
        else
        {
            Hide();
        }
    }

    private void Hide()
    {
        // Command Palette hides fallback items whose title is empty. The title falls back to the
        // command's name, so the command must be a nameless no-op too.
        Command = new NoOpCommand();
        Title = string.Empty;
        Subtitle = string.Empty;
        MoreCommands = [];
    }
}
