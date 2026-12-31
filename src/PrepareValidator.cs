using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace FasterSL;

/// <summary>客户端接受房主的重载请求之前，确认存档属于当前这一局、重放计划自身没有矛盾。</summary>
internal static class PrepareValidator
{
	/// <returns>null 表示可以接受，否则是拒绝的原因。</returns>
	public static string? Check(SerializableRun? run, RewindPlan? plan, RunState? current, ulong localId, ulong hostId)
	{
		if (current == null)
		{
			return "本机不在对局中";
		}
		return CheckRun(run, current.Players.Select(p => p.NetId), current.Rng.StringSeed, localId, hostId)
			?? (plan == null ? null : CheckPlan(plan, run!.Players.Select(p => p.NetId).ToHashSet()));
	}

	public static string? CheckRun(SerializableRun? run, IEnumerable<ulong> currentPlayers, string currentSeed, ulong localId, ulong hostId)
	{
		if (run?.Players == null || run.Acts == null || run.MapPointHistory == null)
		{
			return "存档内容不完整";
		}
		HashSet<ulong> players = run.Players.Select(p => p.NetId).ToHashSet();
		if (players.Count != run.Players.Count || !players.Contains(localId) || !players.Contains(hostId) || !players.SetEquals(currentPlayers))
		{
			return "存档里的玩家和当前对局不一致";
		}
		if (run.SerializableRng?.Seed != currentSeed)
		{
			return "存档不属于当前对局";
		}
		if (run.CurrentActIndex < 0 || run.CurrentActIndex >= run.Acts.Count)
		{
			return "存档的幕数无效";
		}
		return null;
	}

	public static string? CheckPlan(RewindPlan plan, HashSet<ulong> players)
	{
		if (plan.ChoiceIds.Count > players.Count || plan.RewardIds.Count > players.Count)
		{
			return "重放计划的玩家编号数量不对";
		}
		if (plan.Ids.Count != 0 && plan.Ids.Count != plan.Events.Count)
		{
			return "重放计划的动作编号数量不对";
		}
		int turn = 0;
		int index = 0;
		foreach ((int nextTurn, int nextIndex) in plan.TurnStarts)
		{
			if (nextTurn <= turn || nextIndex < index || nextIndex > plan.Events.Count)
			{
				return "重放计划的回合顺序不对";
			}
			turn = nextTurn;
			index = nextIndex;
		}
		if (turn == 0 || turn != plan.TargetTurn)
		{
			return "重放计划的目标回合不对";
		}
		foreach (CombatReplayEvent e in plan.Events)
		{
			if (e.eventType != CombatReplayEventType.ResumeAction && (e.playerId is not ulong id || !players.Contains(id)))
			{
				return "重放计划包含不在对局里的玩家";
			}
		}
		return null;
	}
}
