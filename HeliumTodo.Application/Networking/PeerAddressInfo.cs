// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

namespace HeliumTodo.Application.Networking;

public sealed record PeerAddressInfo
{
    /// <summary>对方的节点 id。</summary>
    public string PeerId { get; init; } = "";

    /// <summary>对方的显示名。</summary>
    public string DisplayName { get; init; } = "";

    /// <summary>对方的地址（host:port，IPv6 带方括号）。</summary>
    public string Endpoint { get; init; } = "";

    /// <summary>到对方的往返延迟（毫秒）；0 表示还没测出来。</summary>
    public int RoundTripMs { get; init; }
}