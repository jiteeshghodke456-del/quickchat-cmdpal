// Copyright (c) QuickChat contributors. Licensed under the MIT license.
// Based on Microsoft's Command Palette extension template (MIT license).

using Microsoft.CommandPalette.Extensions;
using Shmuelie.WinRTServer;
using Shmuelie.WinRTServer.CsWinRT;

namespace QuickChat;

public static class Program
{
    [MTAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "-RegisterProcessAsComServer")
        {
            global::Shmuelie.WinRTServer.ComServer server = new();
            ManualResetEvent extensionDisposedEvent = new(false);

            // One extension instance serves every request from Command Palette.
            QuickChatExtension extensionInstance = new(extensionDisposedEvent);
            server.RegisterClass<QuickChatExtension, IExtension>(() => extensionInstance);
            server.Start();

            // Wait until Command Palette disposes the extension, then exit.
            extensionDisposedEvent.WaitOne();
            server.Stop();
            server.UnsafeDispose();
        }
        else
        {
            Console.WriteLine("QuickChat is a PowerToys Command Palette extension. Open Command Palette (Win+Alt+Space) to use it.");
        }
    }
}
