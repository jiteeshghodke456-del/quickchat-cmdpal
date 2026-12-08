<p align="center"><img src="docs/icon.png" width="96" alt="QuickChat icon"></p>

# QuickChat for WhatsApp

**Type a person's name in PowerToys Command Palette and get their WhatsApp chat, voice call or video call as a search result.**

```
Win + Alt + Space  →  "rahul"

  Results
  👤 Rahul Kumar          WhatsApp · +91 98765 43210 · Mobile        Enter = Message
  👤 Rahul                WhatsApp · +91 91234 56789
  👤 Priya Rahulkar       WhatsApp · +91 99887 76655
                                         Ctrl+K → Voice call · Video call · Copy number
```

QuickChat is a free, open-source extension for [PowerToys Command Palette](https://learn.microsoft.com/windows/powertoys/command-palette/overview), the search launcher in Microsoft PowerToys.

> QuickChat is an independent project. It is not made by, endorsed by or affiliated with WhatsApp or Meta.

## Features

- **Contacts in the main search.** Type a name and up to three matching contacts appear in the Command Palette results.
- **Message:** Enter opens the chat in WhatsApp Desktop (or WhatsApp Web).
- **Voice and video call:** Ctrl+Shift+C / Ctrl+Shift+V, or Ctrl+K. QuickChat opens the chat and presses WhatsApp's call button for you (see [How calling works](#how-calling-works)).
- **Smart matching:** first names, surnames, `ra ku` for *Rahul Kumar*, initials (`rk`), accents (`jose` finds *José*), Hindi and other scripts, and digits of a number.
- **Message unsaved numbers:** type a phone number and press Enter.
- **Several numbers per person:** mobile numbers come first; the others are in the Ctrl+K menu.
- **Private:** your contacts stay on your PC. Nothing is uploaded and there are no accounts, servers or tracking.

## Why do I need to import contacts?

WhatsApp does not let other apps read your WhatsApp contact list. Your WhatsApp contacts are your phone's contacts, though, so QuickChat reads an export of those (a `.vcf` or `.csv` file). You only need to do this once, plus again whenever you want to add new people.

## Requirements

- Windows 10 (version 2004 or later) or Windows 11
- [PowerToys](https://learn.microsoft.com/windows/powertoys/install) with **Command Palette** turned on
- [WhatsApp Desktop](https://www.whatsapp.com/download) for calls (chats also work with WhatsApp Web)
- To build it: the [.NET 10 SDK](https://dotnet.microsoft.com/download) (the install script can install it for you)

## Install

1. Turn on **Developer Mode**: Settings → System → For developers → Developer Mode. Windows needs this to install an app package you built yourself.
2. Download this repository (Code → Download ZIP, then extract it), or `git clone` it.
3. In the folder, right-click an empty area → **Open in Terminal**, then run:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\install.ps1
   ```
4. Open Command Palette (**Win+Alt+Space**). If QuickChat isn't there yet, type `reload` and choose **Reload Command Palette extensions**.

To update, download the new version and run `install.ps1` again. To remove it, run `uninstall.ps1`.

**Using Visual Studio instead:** open `QuickChat.sln`, choose the `x64` platform, then **Build → Deploy Solution**.

## Import your contacts

Pick one, then save the file in **`Documents\QuickChat`** (the install script creates this folder and opens it):

| Where your contacts are | How to export |
|---|---|
| Google Contacts (most Android phones) | [contacts.google.com](https://contacts.google.com) → **Export** → *vCard (for iOS Contacts)* or *Google CSV* |
| Android phone | Contacts app → ⋮ → *Manage contacts* → *Export* → `.vcf` |
| iPhone / iCloud | [icloud.com](https://www.icloud.com/contacts) → Contacts → select all → ⚙ → *Export vCard* |
| Outlook | Outlook → *People* → *Manage contacts* → *Export contacts* (CSV) |
| Your own list | A CSV with a `Name` column and a `Phone` (or `Mobile`, `WhatsApp`) column |

QuickChat notices new or changed files in that folder by itself. Duplicate people across several files are merged.

Numbers saved without a country code (for example `98765 43210`) get the **default country code**, which is **91 (India)** out of the box. Change it in settings if you are elsewhere.

## Use it

| Do this | To |
|---|---|
| Win+Alt+Space, type a name | See matching contacts in the results |
| Enter | Open the WhatsApp chat |
| Ctrl+Shift+C | Voice call |
| Ctrl+Shift+V | Video call |
| Ctrl+K | All actions: calls, other numbers, copy number |
| Type a phone number | Message a number that isn't saved |
| Open **WhatsApp contacts** | Browse and search all contacts |

**Want contacts mixed in with apps instead of at the bottom?** Command Palette shows extension results in a *Fallbacks* section below apps and files. To rank them with everything else: Command Palette → Settings → Extensions → **QuickChat for WhatsApp** → open each *WhatsApp contact (match 1/2/3)* entry and turn on **Include in global results**. You can also give the extension an alias there (for example `wa`) to jump straight to the contacts page.

## Settings

Command Palette → Settings → Extensions → QuickChat for WhatsApp:

| Setting | Default | What it does |
|---|---|---|
| Contacts files or folders | `Documents\QuickChat` | Files or folders to read, separated by `;` |
| Default country code | `91` | Added to numbers saved without a code |
| Contacts shown in the main search | 3 | 0 to 3 |
| Start calls automatically | On | Off = calls just open the chat |
| Voice / video call button names | `Voice call\|Audio call` / `Video call` | Change these if WhatsApp is in another language |
| Open chats in WhatsApp Web | Off | Use the browser instead of the desktop app |

## How calling works

WhatsApp has a link for opening a chat (`whatsapp://send?phone=…`), but none for starting a call. So for calls, QuickChat:

1. opens the chat with that link, then
2. runs a small PowerShell helper ([`Press-WhatsAppCallButton.ps1`](QuickChat/Scripts/Press-WhatsAppCallButton.ps1)) that uses **Windows UI Automation**, the accessibility interface that screen readers use, to find and press WhatsApp's call button.

**It cannot call the wrong person.** The helper only presses a button after it sees the expected contact's name or number in the chat header, on the same row as the call button. If anything doesn't match (the chat didn't open, the number isn't on WhatsApp, the button has a different name), it presses nothing and leaves the chat open for you. It never types, uses the mouse or reads your messages, and it gives up after 12 seconds.

WhatsApp can rename or move its buttons in an update. If calls stop starting, check the button names (hover over the call button in WhatsApp) and update them in settings.

## Troubleshooting

- **QuickChat doesn't appear in Command Palette.** Type `reload` → *Reload Command Palette extensions*. Make sure `install.ps1` finished without errors.
- **No contacts.** Open **WhatsApp contacts** → *Import your contacts to get started* to see which files were loaded and any errors.
- **Wrong country code on some numbers.** Set the default country code, or save numbers with `+` and the code in your phone.
- **"Phone number shared via url is invalid" in WhatsApp.** That number isn't on WhatsApp.
- **Calls only open the chat.** Make sure *Start calls automatically* is on and the button names match your WhatsApp. Calls need WhatsApp Desktop, not WhatsApp Web.

## Development

```
QuickChat/
  Contacts/      vCard and CSV import, phone-number cleanup, search ranking (plain .NET, unit tested)
  Pages/         Contacts page, setup page, the main-search result slots, list items
  Commands/      Message and call commands
  WhatsApp/      Opening chats and starting the call helper
  Scripts/       Press-WhatsAppCallButton.ps1 (UI Automation)
  Helpers/       Settings
tests/QuickChat.Tests/   36 tests for import and search; run with: dotnet test tests/QuickChat.Tests
```

The project follows Microsoft's official [Command Palette extension template](https://learn.microsoft.com/windows/powertoys/command-palette/creating-an-extension). The contact code has no Windows dependencies, so its tests run on any OS.

Ideas and pull requests are welcome: Telegram and Signal support, reading contacts straight from Outlook or Google, or a Windows notification when a call can't be started.

## License

[MIT](LICENSE). The project structure is based on Microsoft's Command Palette extension template, which is also MIT licensed.
