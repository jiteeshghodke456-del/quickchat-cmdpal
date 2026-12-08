// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using System.Runtime.InteropServices;
using Microsoft.CommandPalette.Extensions;

namespace QuickChat;

// This GUID must match the two ClassId values in Package.appxmanifest.
[Guid("DFE8C10A-6286-4133-98B7-25D602AF6752")]
public sealed partial class QuickChatExtension : IExtension, IDisposable
{
    private readonly ManualResetEvent _extensionDisposedEvent;
    private readonly QuickChatCommandsProvider _provider = new();

    public QuickChatExtension(ManualResetEvent extensionDisposedEvent)
    {
        _extensionDisposedEvent = extensionDisposedEvent;
    }

    public object? GetProvider(ProviderType providerType) => providerType switch
    {
        ProviderType.Commands => _provider,
        _ => null,
    };

    public void Dispose() => _extensionDisposedEvent.Set();
}
