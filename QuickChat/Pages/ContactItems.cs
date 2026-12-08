// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using QuickChat.Commands;
using QuickChat.Contacts;
using QuickChat.WhatsApp;
using Windows.System;

namespace QuickChat.Pages;

/// <summary>Builds the list entries and context-menu actions for contacts.</summary>
internal static class ContactItems
{
    /// <summary>Main action Message; Ctrl+K menu: voice call, video call, other numbers, copy number.</summary>
    public static void Fill(CommandItem item, Contact contact, WhatsAppLauncher launcher)
    {
        var primary = contact.Primary;
        item.Command = new OpenChatCommand(launcher, primary.Digits);
        item.Title = contact.Name;
        item.Subtitle = Subtitle(contact);
        item.Icon = Icons.Contact;
        item.MoreCommands = BuildMoreCommands(contact.Name, contact.Numbers, launcher);
    }

    public static ListItem Create(Contact contact, WhatsAppLauncher launcher)
    {
        var item = new ListItem();
        Fill(item, contact, launcher);
        item.Tags = [new Tag("WhatsApp")];
        return item;
    }

    /// <summary>An entry for a number typed into the search box that is not saved as a contact.</summary>
    public static void FillForNumber(CommandItem item, string digits, WhatsAppLauncher launcher)
    {
        var display = "+" + digits;
        item.Command = new OpenChatCommand(launcher, digits);
        item.Title = $"Message {display} on WhatsApp";
        item.Subtitle = "Number not in your contacts";
        item.Icon = Icons.Dialpad;
        item.MoreCommands = BuildMoreCommands(display, new[] { new ContactNumber(display, digits, string.Empty) }, launcher);
    }

    public static ListItem CreateForNumber(string digits, WhatsAppLauncher launcher)
    {
        var item = new ListItem();
        FillForNumber(item, digits, launcher);
        return item;
    }

    private static string Subtitle(Contact contact)
    {
        var p = contact.Primary;
        var label = p.Label.Length > 0 ? $" · {p.Label}" : string.Empty;
        var more = contact.Numbers.Count > 1 ? $" · +{contact.Numbers.Count - 1} more" : string.Empty;
        return $"WhatsApp · {p.Display}{label}{more}";
    }

    private static IContextItem[] BuildMoreCommands(string name, IReadOnlyList<ContactNumber> numbers, WhatsAppLauncher launcher)
    {
        var primary = numbers[0];
        var items = new List<IContextItem>
        {
            new CommandContextItem(new CallCommand(launcher, name, primary.Digits, CallKind.Voice))
            {
                RequestedShortcut = KeyChordHelpers.FromModifiers(ctrl: true, shift: true, vkey: VirtualKey.C),
            },
            new CommandContextItem(new CallCommand(launcher, name, primary.Digits, CallKind.Video))
            {
                RequestedShortcut = KeyChordHelpers.FromModifiers(ctrl: true, shift: true, vkey: VirtualKey.V),
            },
        };

        foreach (var other in numbers.Skip(1))
        {
            var label = other.Label.Length > 0 ? $" ({other.Label})" : string.Empty;
            items.Add(new CommandContextItem(new OpenChatCommand(launcher, other.Digits, $"Message {other.Display}{label}")));
        }

        items.Add(new CommandContextItem(new CopyTextCommand(primary.Display) { Name = "Copy number" }));
        return items.ToArray();
    }
}
