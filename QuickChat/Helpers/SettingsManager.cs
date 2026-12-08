// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using Microsoft.CommandPalette.Extensions.Toolkit;

namespace QuickChat;

/// <summary>Settings shown in Command Palette → Settings → Extensions → QuickChat for WhatsApp.</summary>
internal sealed partial class SettingsManager : JsonSettingsManager
{
    private const string Namespace = "QuickChat";

    private readonly TextSetting _contactsLocation = new(
        Namespaced(nameof(ContactsLocation)),
        "Contacts files or folders",
        $"Paths to .vcf or .csv contact exports, or folders that hold them. Separate several with ';'. Leave empty to use {DefaultContactsFolder}.",
        string.Empty)
    { Placeholder = DefaultContactsFolder };

    private readonly TextSetting _countryCode = new(
        Namespaced(nameof(CountryCode)),
        "Default country code",
        "Added to numbers saved without one, for example 91 for India or 1 for the US. Digits only.",
        "91");

    private readonly ChoiceSetSetting _mainSearchResults = new(
        Namespaced(nameof(MainSearchResults)),
        "Contacts shown in the main search",
        "How many matching contacts appear when you type a name on the Command Palette home page.",
        [
            new("3 contacts", "3"),
            new("2 contacts", "2"),
            new("1 contact", "1"),
            new("None (use the QuickChat page only)", "0"),
        ]);

    private readonly ToggleSetting _pressCallButton = new(
        Namespaced(nameof(PressCallButton)),
        "Start calls automatically",
        "For voice and video calls, open the chat and press WhatsApp's call button for you. It only presses it after checking that the right chat is open. Turn off to just open the chat.",
        true);

    private readonly TextSetting _voiceCallLabels = new(
        Namespaced(nameof(VoiceCallLabels)),
        "Voice call button names",
        "Names of WhatsApp's voice call button, separated by '|'. Change these if your WhatsApp is not in English.",
        "Voice call|Audio call");

    private readonly TextSetting _videoCallLabels = new(
        Namespaced(nameof(VideoCallLabels)),
        "Video call button names",
        "Names of WhatsApp's video call button, separated by '|'.",
        "Video call");

    private readonly ToggleSetting _useWhatsAppWeb = new(
        Namespaced(nameof(UseWhatsAppWeb)),
        "Open chats in WhatsApp Web",
        "Use web.whatsapp.com in your browser instead of the WhatsApp desktop app. Calls need the desktop app.",
        false);

    public SettingsManager()
    {
        FilePath = SettingsJsonPath();

        Settings.Add(_contactsLocation);
        Settings.Add(_countryCode);
        Settings.Add(_mainSearchResults);
        Settings.Add(_pressCallButton);
        Settings.Add(_voiceCallLabels);
        Settings.Add(_videoCallLabels);
        Settings.Add(_useWhatsAppWeb);

        LoadSettings();

        Settings.SettingsChanged += (_, _) =>
        {
            SaveSettings();
            Changed?.Invoke(this, EventArgs.Empty);
        };
    }

    /// <summary>Raised after the user saves new settings.</summary>
    public event EventHandler? Changed;

    public static string DefaultContactsFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "QuickChat");

    public string ContactsLocation => _contactsLocation.Value ?? string.Empty;

    /// <summary>Gets the files and folders to read contacts from.</summary>
    public IReadOnlyList<string> ContactSources
    {
        get
        {
            var parts = ContactsLocation.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return parts.Length > 0 ? parts : [DefaultContactsFolder];
        }
    }

    public string CountryCode => new((_countryCode.Value ?? string.Empty).Where(char.IsAsciiDigit).ToArray());

    public int MainSearchResults => int.TryParse(_mainSearchResults.Value, out var n) ? Math.Clamp(n, 0, MaxMainSearchResults) : 3;

    public bool PressCallButton => _pressCallButton.Value;

    public string VoiceCallLabels => _voiceCallLabels.Value ?? string.Empty;

    public string VideoCallLabels => _videoCallLabels.Value ?? string.Empty;

    public bool UseWhatsAppWeb => _useWhatsAppWeb.Value;

    /// <summary>Gets the number of result slots registered with Command Palette (the setting can show fewer).</summary>
    public const int MaxMainSearchResults = 3;

    internal static string SettingsJsonPath()
    {
        var directory = Utilities.BaseSettingsPath(Namespace);
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "settings.json");
    }

    private static string Namespaced(string propertyName) => $"{Namespace}.{propertyName}";
}
