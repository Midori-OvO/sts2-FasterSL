using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Connection;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;

namespace FasterSL;

/// <summary>
/// 在游戏反序列化之前检查本 mod 的数据包：方向、大小，以及包头里的发送者必须等于连接的真实身份。
/// 游戏自己的消息原样放行。
/// </summary>
internal static class PacketGate
{
	private const int HeaderBytes = 9;

	private const int MaxSmallBytes = 64;

	private const int MaxPrepareBytes = 4 * 1024 * 1024;

	private static readonly HashSet<Type> FromHost = new HashSet<Type>
	{
		typeof(ReloadPrepareMessage),
		typeof(ReloadGoMessage),
		typeof(ReloadAbortMessage),
		typeof(RewindResumeMessage),
		typeof(RewindStopMessage),
		typeof(ReloadCompleteMessage),
		typeof(ReloadFailedMessage)
	};

	private static readonly HashSet<Type> FromClient = new HashSet<Type>
	{
		typeof(ReloadReadyMessage),
		typeof(RewindDoneMessage),
		typeof(RewindStoppedMessage),
		typeof(ReloadLoadedMessage),
		typeof(ReloadFailedMessage)
	};

	private static readonly HashSet<(ulong, Type)> Reported = new HashSet<(ulong, Type)>();

	/// <summary>为 false 时不解析 Prepare 的内容，多人重载不可用。</summary>
	public static bool Active { get; private set; }

	public static void Apply(Harmony harmony)
	{
		try
		{
			Patch(harmony, typeof(NetHostGameService), nameof(HostPrefix));
			Patch(harmony, typeof(NetClientGameService), nameof(ClientPrefix));
			Active = true;
		}
		catch (Exception ex)
		{
			Reloader.Info("[补丁失败] 数据包检查不可用，多人重载已停用：" + ex.Message);
		}
	}

	private static void Patch(Harmony harmony, Type service, string prefix)
	{
		if (AccessTools.DeclaredField(service, "_handshakeManager")?.FieldType != typeof(HandshakeManager))
		{
			throw new MissingFieldException(service.Name, "_handshakeManager");
		}
		harmony.Patch(AccessTools.DeclaredMethod(service, "OnPacketReceived") ?? throw new MissingMethodException(service.Name, "OnPacketReceived"),
			prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(PacketGate), prefix)));
	}

	private static bool HostPrefix(ulong senderId, byte[] packetBytes, HandshakeManager ____handshakeManager)
	{
		return ____handshakeManager.IsHandshaking(senderId) || Accept(senderId, packetBytes, FromClient);
	}

	private static bool ClientPrefix(NetClientGameService __instance, ulong senderId, byte[] packetBytes, HandshakeManager ____handshakeManager)
	{
		if (__instance.NetClient == null)
		{
			return true;
		}
		ulong host = __instance.HostNetId;
		return ____handshakeManager.IsHandshaking(host) || Accept(senderId, packetBytes, FromHost, host);
	}

	private static bool Accept(ulong senderId, byte[] bytes, HashSet<Type> allowed, ulong? host = null)
	{
		if (bytes.Length == 0 || !MessageTypes.TryGetMessageType(bytes[0], out Type? type) || type == null
			|| (!FromHost.Contains(type) && !FromClient.Contains(type)))
		{
			return true;
		}
		string? problem = null;
		if (!allowed.Contains(type))
		{
			problem = "方向不对";
		}
		else if (bytes.Length < HeaderBytes || bytes.Length > (type == typeof(ReloadPrepareMessage) ? MaxPrepareBytes : MaxSmallBytes))
		{
			problem = $"大小异常（{bytes.Length} 字节）";
		}
		else if (BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(1)) != senderId || (host != null && host != senderId))
		{
			problem = "发送者与连接不符";
		}
		if (problem == null)
		{
			return true;
		}
		if (Reported.Add((senderId, type)))
		{
			Reloader.Info($"丢弃来自 {senderId} 的 {type.Name}：{problem}");
		}
		return false;
	}
}
