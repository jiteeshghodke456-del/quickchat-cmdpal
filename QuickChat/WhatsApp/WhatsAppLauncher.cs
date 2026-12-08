// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using System.Diagnostics;
using System.Text;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.System;

namespace QuickChat.WhatsApp;

internal enum CallKind
{
    Voice,
    Video,
}

/// <summary>Opens WhatsApp chats with whatsapp://send links (or WhatsApp Web), and starts calls.</summary>
internal sealed class WhatsAppLauncher
{
    private readonly SettingsManager _settings;
    private bool? _desktopAvailable;
    private DateTime _desktopCheckedUtc;

    public WhatsAppLauncher(SettingsManager settings)
    {
        _settings = settings;
    }

    /// <summary>Gets a value indicating whether the WhatsApp desktop app is installed (it registers the whatsapp: link type).</summary>
    public bool IsDesktopAppInstalled
    {
        get
        {
            if (_desktopAvailable is null || DateTime.UtcNow - _desktopCheckedUtc > TimeSpan.FromMinutes(1))
            {
                try
                {
                    var status = Launcher.QueryUriSupportAsync(new Uri("whatsapp://send"), LaunchQuerySupportType.Uri)
                        .AsTask().GetAwaiter().GetResult();
                    _desktopAvailable = status == LaunchQuerySupportStatus.Available;
                }
                catch (Exception ex)
                {
                    // If the check itself fails, assume the app is there; the worst case is Windows asking which app to use.
                    ExtensionHost.LogMessage($"QuickChat: could not check for WhatsApp Desktop: {ex.Message}");
                    _desktopAvailable = true;
                }

                _desktopCheckedUtc = DateTime.UtcNow;
            }

            return _desktopAvailable.Value;
        }
    }

    /// <summary>Opens the chat with this number. Returns false if WhatsApp Web had to be used because the desktop app is missing.</summary>
    public bool OpenChat(string digits)
    {
        var useDesktop = !_settings.UseWhatsAppWeb && IsDesktopAppInstalled;
        var uri = useDesktop
            ? $"whatsapp://send?phone={digits}"
            : $"https://web.whatsapp.com/send?phone={digits}";
        ShellHelpers.OpenInShell(uri);
        return useDesktop;
    }

    /// <summary>
    /// Opens the chat, then (if enabled) runs the helper script that presses WhatsApp's call button
    /// once it has confirmed that this contact's chat is the one on screen.
    /// </summary>
    /// <returns>A message for the user when the call cannot be started automatically; otherwise null.</returns>
    public string? StartCall(string contactName, string digits, CallKind kind)
    {
        if (_settings.UseWhatsAppWeb || !IsDesktopAppInstalled)
        {
            OpenChat(digits);
            return "Calls need the WhatsApp desktop app. Opened the chat instead.";
        }

        OpenChat(digits);

        if (!_settings.PressCallButton)
        {
            return null;
        }

        var script = Path.Combine(AppContext.BaseDirectory, "Scripts", "Press-WhatsAppCallButton.ps1");
        if (!File.Exists(script))
        {
            return "Chat opened. The call helper script is missing, so press the call button yourself.";
        }

        var labels = kind == CallKind.Voice ? _settings.VoiceCallLabels : _settings.VideoCallLabels;
        var powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");

        var psi = new ProcessStartInfo(powershell)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };

        // Text values go in as Base64 so no name or label can break out of its argument.
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-NonInteractive");
        psi.ArgumentList.Add("-ExecutionPolicy");
        psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-File");
        psi.ArgumentList.Add(script);
        psi.ArgumentList.Add("-ContactNameB64");
        psi.ArgumentList.Add(B64(contactName));
        psi.ArgumentList.Add("-PhoneDigits");
        psi.ArgumentList.Add(digits);
        psi.ArgumentList.Add("-ButtonLabelsB64");
        psi.ArgumentList.Add(B64(labels));

        try
        {
            var process = Process.Start(psi);
            if (process is not null)
            {
                _ = Task.Run(async () =>
                {
                    using (process)
                    {
                        await process.WaitForExitAsync().ConfigureAwait(false);
                        ExtensionHost.LogMessage($"QuickChat: call helper finished with code {process.ExitCode} ({DescribeExitCode(process.ExitCode)})");
                    }
                });
            }
        }
        catch (Exception ex)
        {
            ExtensionHost.LogMessage($"QuickChat: could not start the call helper: {ex.Message}");
            return "Chat opened. Press the call button to start the call.";
        }

        return null;
    }

    private static string B64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    private static string DescribeExitCode(int code) => code switch
    {
        0 => "call button pressed",
        2 => "WhatsApp window not found",
        3 => "the contact's chat did not appear, nothing pressed",
        4 => "call button not found, nothing pressed",
        _ => "unexpected error",
    };
}
