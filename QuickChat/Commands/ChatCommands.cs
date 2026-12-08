// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using Microsoft.CommandPalette.Extensions.Toolkit;
using QuickChat.WhatsApp;

namespace QuickChat.Commands;

/// <summary>Opens the WhatsApp chat with one number.</summary>
internal sealed partial class OpenChatCommand : InvokableCommand
{
    private readonly WhatsAppLauncher _launcher;
    private readonly string _digits;

    public OpenChatCommand(WhatsAppLauncher launcher, string digits, string name = "Message")
    {
        _launcher = launcher;
        _digits = digits;
        Name = name;
        Icon = Icons.Message;
    }

    public override CommandResult Invoke()
    {
        _launcher.OpenChat(_digits);
        return CommandResult.Dismiss();
    }
}

/// <summary>Opens the chat and starts a voice or video call.</summary>
internal sealed partial class CallCommand : InvokableCommand
{
    private readonly WhatsAppLauncher _launcher;
    private readonly string _contactName;
    private readonly string _digits;
    private readonly CallKind _kind;

    public CallCommand(WhatsAppLauncher launcher, string contactName, string digits, CallKind kind)
    {
        _launcher = launcher;
        _contactName = contactName;
        _digits = digits;
        _kind = kind;
        Name = kind == CallKind.Voice ? "Voice call" : "Video call";
        Icon = kind == CallKind.Voice ? Icons.VoiceCall : Icons.VideoCall;
    }

    public override CommandResult Invoke()
    {
        var problem = _launcher.StartCall(_contactName, _digits, _kind);

        // A toast stays visible after the palette closes.
        return problem is null
            ? CommandResult.Dismiss()
            : CommandResult.ShowToast(new ToastArgs { Message = problem, Result = CommandResult.Dismiss() });
    }
}

internal static class Icons
{
    // Segoe Fluent Icons glyphs.
    public static readonly IconInfo Message = new("");
    public static readonly IconInfo VoiceCall = new("");
    public static readonly IconInfo VideoCall = new("");
    public static readonly IconInfo Contact = new("");
    public static readonly IconInfo Dialpad = new("");
    public static readonly IconInfo Folder = new("");
    public static readonly IconInfo Refresh = new("");
    public static readonly IconInfo Help = new("");
    public static readonly IconInfo Settings = new("");
    public static readonly IconInfo App = IconHelpers.FromRelativePath("Assets\\StoreLogo.png");
}
