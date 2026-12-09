using UdonSharp;
using UnityEngine;
using VRC.SDK3.Data;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using VRC.Udon.Common;

namespace myro.arcade
{
	[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
	public class SharedScoreboard : UdonSharpBehaviour
	{
		private const int MaxScores = 64;

		[UdonSynced]
		private string _syncedScoreboard = "[]";

		private DataList _ranking = new DataList();
		private DataList _observedRuns = new DataList();
		private DataList _connectedScoreboards = new DataList();
		private bool _serializationRetryScheduled;

		public void RegisterBehaviour(UdonSharpBehaviour behaviour)
		{
			if (_connectedScoreboards.IndexOf(behaviour) == -1)
				_connectedScoreboards.Add(behaviour);
		}

		public DataList GetRanking()
		{
			return _ranking;
		}

		public void RecordFinishedRun(GameObject cabinet, long score, long finishedAt)
		{
			VRCPlayerApi player = NetworkCalling.CallingPlayer;
			if (!NetworkCalling.InNetworkCall || !Utilities.IsValid(player)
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
