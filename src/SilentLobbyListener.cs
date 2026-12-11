using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;

namespace FasterSL;

internal sealed class SilentLobbyListener : ILoadRunLobbyListener
{
	public void PlayerConnected(LoadRunLobbyPlayer player) { }
	public void RemotePlayerDisconnected(ulong playerId) { }
	public void PlayerReadyChanged(ulong playerId) { }
	public void BeginRun() { }

	public Task<bool> ShouldAllowRunToBegin() => Task.FromResult(true);

	public void LocalPlayerDisconnected(NetErrorInfo info)
	{
		Reloader.Info("[重载] 临时大厅收到本地断线：" + info);
	}
}
