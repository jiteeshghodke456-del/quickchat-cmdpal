// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using QuickChat.Commands;
using QuickChat.Contacts;

namespace QuickChat.Pages;

/// <summary>Explains how to get contacts into QuickChat and shows what was loaded.</summary>
internal sealed partial class SetupPage : ContentPage
{
    private readonly ContactStore _store;
    private readonly SettingsManager _settings;

    public SetupPage(ContactStore store, SettingsManager settings)
    {
        _store = store;
        _settings = settings;
        Icon = Icons.Help;
        Title = "Set up QuickChat";
        Name = "Open";
        Commands =
        [
            new CommandContextItem(new AnonymousCommand(OpenContactsFolder) { Name = "Open contacts folder", Icon = Icons.Folder, Result = CommandResult.KeepOpen() }),
            new CommandContextItem(new AnonymousCommand(Reload) { Name = "Reload contacts", Icon = Icons.Refresh, Result = CommandResult.KeepOpen() }),
            new CommandContextItem(_settings.Settings.SettingsPage) { Title = "QuickChat settings", Icon = Icons.Settings },
        ];
    }

    public override IContent[] GetContent()
    {
        var contacts = _store.Contacts;
        var files = _store.LoadedFiles.Count == 0
            ? "_none yet_"
            : string.Join("\n", _store.LoadedFiles.Select(f => $"- `{f}`"));
        var problems = string.IsNullOrEmpty(_store.LastError)
            ? string.Empty
            : $"\n\n**Problems:**\n\n{string.Join("\n", _store.LastError.Split(Environment.NewLine).Select(e => $"- {e}"))}";

        var body = $"""
            # QuickChat for WhatsApp

            **Loaded {contacts.Count} contacts** from:

            {files}{problems}

            ## Import your contacts (one time)

            WhatsApp does not let other apps read its contact list, so QuickChat uses an export of your phone's contacts.

            **From Google Contacts (Android phones usually sync here):**
            1. Open [contacts.google.com](https://contacts.google.com) and select **Export**.
            2. Choose **vCard (for iOS Contacts)** or **Google CSV**.
            3. Save the file into **`{SettingsManager.DefaultContactsFolder}`**.

            **From an Android phone directly:** Contacts app → ⋮ → *Manage contacts* → *Export* → `.vcf` file. Copy it to the folder above.

            **From an iPhone:** iCloud.com → Contacts → select all → ⚙ → *Export vCard*.

            Use **Open contacts folder** (Ctrl+K) to create and open the folder. QuickChat picks up new or changed files automatically; you can also point it to other files in **QuickChat settings**.

            ## Use it
            - Open Command Palette (**Win+Alt+Space**) and type a name. Matching contacts appear in the results.
            - **Enter** opens the WhatsApp chat. **Ctrl+K** shows voice call, video call, other numbers and copy.
            - Type a phone number to message someone who is not saved.

            Numbers saved without a country code get **+{_settings.CountryCode}** (change it in settings).

            ## Privacy
            Your contacts stay on this PC. QuickChat reads the files you give it, keeps them in memory and only hands a phone number to WhatsApp when you choose a contact.
            """;

        return [new MarkdownContent(body)];
    }

    private void OpenContactsFolder()
    {
        var folder = SettingsManager.DefaultContactsFolder;
        Directory.CreateDirectory(folder);
        ShellHelpers.OpenInShell(folder);
    }

    private void Reload()
    {
        _store.Invalidate();
        RaiseItemsChanged();
        new ToastStatusMessage($"Loaded {_store.Contacts.Count} contacts").Show();
    }
}
