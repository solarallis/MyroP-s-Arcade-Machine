using UdonSharp;
using UnityEngine;
using VRC.SDK3.Data;
using VRC.SDK3.Persistence;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using VRC.Udon.Common;

namespace myro.arcade
{
	public enum ArcadeGame
	{
		None,
		Melon,
		HeliCave
	}

	[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
	public class SharedScoreboard : UdonSharpBehaviour
	{
		private const int MaxScores = 64;

		[Tooltip("Optionally display saved personal bests from players in this instance for one game.")]
		public ArcadeGame PersistentPersonalBests;

		[UdonSynced]
		private string _syncedScoreboard = "[]";

		private DataList _ranking = new DataList();
		private DataList _observedRuns = new DataList();
		private DataList _connectedScoreboards = new DataList();
		private bool _serializationRetryScheduled;
		private DataList _restoredPlayers = new DataList();
		private DataDictionary _availableBests = new DataDictionary();
		private DataList _persistentRanking = new DataList();
		private long _pendingPersonalBest = -1;

		public void RegisterBehaviour(UdonSharpBehaviour behaviour)
		{
			if (_connectedScoreboards.IndexOf(behaviour) == -1)
				_connectedScoreboards.Add(behaviour);
		}

		public DataList GetRanking()
		{
			return PersistentPersonalBests == ArcadeGame.None ? _ranking : _persistentRanking;
		}

		public void SaveLocalBest(ArcadeGame game, long score)
		{
			if (PersistentPersonalBests != game || game == ArcadeGame.None || score < 0)
				return;

			if (score > _pendingPersonalBest)
				_pendingPersonalBest = score;

			VRCPlayerApi localPlayer = Networking.LocalPlayer;
			if (Utilities.IsValid(localPlayer) && _restoredPlayers.Contains(localPlayer.playerId))
				WritePendingBest(localPlayer);
		}

		private string PersistenceKey()
		{
			return PersistentPersonalBests == ArcadeGame.Melon
				? "myrop.arcade.v1.melon.best"
				: "myrop.arcade.v1.helicave.best";
		}

		private void WritePendingBest(VRCPlayerApi localPlayer)
		{
			if (_pendingPersonalBest < 0)
				return;

			string key = PersistenceKey();
			if (!PlayerData.TryGetLong(localPlayer, key, out long best) || _pendingPersonalBest > best)
				PlayerData.SetLong(key, _pendingPersonalBest);

			_pendingPersonalBest = -1;
		}

		public override void OnPlayerRestored(VRCPlayerApi player)
		{
			if (PersistentPersonalBests == ArcadeGame.None)
				return;

			if (!_restoredPlayers.Contains(player.playerId))
				_restoredPlayers.Add(player.playerId);

			if (player.isLocal)
				WritePendingBest(player);

			UpdateAvailableBest(player);
		}

		public override void OnPlayerDataUpdated(VRCPlayerApi player, PlayerData.Info[] infos)
		{
			if (PersistentPersonalBests != ArcadeGame.None && _restoredPlayers.Contains(player.playerId))
				UpdateAvailableBest(player);
		}

		public override void OnPlayerLeft(VRCPlayerApi player)
		{
			_restoredPlayers.Remove(player.playerId);
			if (_availableBests.Remove(player.playerId))
				RefreshPersistentRanking();
		}

		private void UpdateAvailableBest(VRCPlayerApi player)
		{
			int id = player.playerId;
			if (!PlayerData.TryGetLong(player, PersistenceKey(), out long best))
			{
				if (_availableBests.Remove(id))
					RefreshPersistentRanking();
				return;
			}

			string score = best.ToString();
			if (_availableBests.TryGetValue(id, out DataToken oldEntry) && oldEntry.DataList[2].String == score)
				return;

			DataList entry = new DataList();
			entry.Add(id.ToString());
			entry.Add(player.displayName);
			entry.Add(score);
			_availableBests[id] = entry;
			RefreshPersistentRanking();
		}

		private void RefreshPersistentRanking()
		{
			_persistentRanking.Clear();
			DataList entries = _availableBests.GetValues();
			for (int i = 0; i < entries.Count; i++)
				InsertRanked(_persistentRanking, entries[i].DataList);

			RefreshDisplays();
		}

		public void RecordFinishedRun(GameObject cabinet, long score, long finishedAt)
		{
			VRCPlayerApi player = NetworkCalling.CallingPlayer;
			if (PersistentPersonalBests != ArcadeGame.None || !NetworkCalling.InNetworkCall || !Utilities.IsValid(player)
				|| !Networking.IsOwner(player, cabinet) || score < 0 || finishedAt <= 0)
				return;

			string runId = player.playerId + ":" + Networking.GetUniqueName(cabinet) + ":" + finishedAt;
			DataList entry = new DataList();
			entry.Add(runId);
			entry.Add(player.displayName);
			entry.Add(score.ToString());

			// Every observer keeps the runs it saw so a new scoreboard owner can recover a pending update.
			InsertRanked(_observedRuns, entry);
			if (Networking.IsOwner(gameObject) && InsertRanked(_ranking, entry))
				PublishRanking();
		}

		private bool InsertRanked(DataList ranking, DataList entry)
		{
			string runId = entry[0].String;
			long score = long.Parse(entry[2].String);
			int insertAt = ranking.Count;
			for (int i = 0; i < ranking.Count; i++)
			{
				DataList current = ranking[i].DataList;
				string currentId = current[0].String;
				if (currentId == runId)
					return false;

				if (insertAt != ranking.Count)
					continue;

				long currentScore = long.Parse(current[2].String);
				if (score > currentScore || (score == currentScore && string.CompareOrdinal(runId, currentId) < 0))
					insertAt = i;
			}

			if (insertAt >= MaxScores)
				return false;

			ranking.Insert(insertAt, entry);
			if (ranking.Count > MaxScores)
				ranking.RemoveAt(MaxScores);

			return true;
		}

		private void RefreshDisplays()
		{
			for (int i = 0; i < _connectedScoreboards.Count; i++)
			{
				UdonSharpBehaviour behaviour = (UdonSharpBehaviour)_connectedScoreboards[i].Reference;
				if (Utilities.IsValid(behaviour))
					behaviour.SendCustomEvent("RequestScoreboardUpdate");
			}
		}

		private void PublishRanking()
		{
			if (VRCJson.TrySerializeToJson(_ranking, JsonExportType.Minify, out DataToken result))
			{
				_syncedScoreboard = result.String;
				RequestSerialization();
				RefreshDisplays();
			}
		}

		public override void OnDeserialization()
		{
			if (VRCJson.TryDeserializeFromJson(_syncedScoreboard, out DataToken result) && result.TokenType == TokenType.DataList)
			{
				_ranking = result.DataList;
				RefreshDisplays();
			}
		}

		public override void OnOwnershipTransferred(VRCPlayerApi player)
		{
			if (!player.isLocal)
				return;

			bool changed = false;
			for (int i = 0; i < _observedRuns.Count; i++)
			{
				if (InsertRanked(_ranking, _observedRuns[i].DataList))
					changed = true;
			}

			if (changed)
				PublishRanking();
		}

		public override void OnPostSerialization(SerializationResult result)
		{
			if (!result.success && !_serializationRetryScheduled && Networking.IsOwner(gameObject))
			{
				_serializationRetryScheduled = true;
				SendCustomEventDelayedSeconds(nameof(_RetrySerialization), 1f);
			}
		}

		public void _RetrySerialization()
		{
			_serializationRetryScheduled = false;
			if (Networking.IsOwner(gameObject))
				RequestSerialization();
		}
	}
}
