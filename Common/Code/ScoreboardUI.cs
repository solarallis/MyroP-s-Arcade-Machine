
using TMPro;
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Data;
using VRC.SDKBase;
using VRC.Udon;

namespace myro.arcade
{
	[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
	public class ScoreboardUI : UdonSharpBehaviour
	{
		public GameSettings GameSettingsInstance;
		public TextMeshProUGUI[] Names;
		public TextMeshProUGUI[] Scores;
		public TextMeshProUGUI	 TextScoreboard;
		public GameObject ScoreboardWrapper;
		public int MaxLengthName = 10;
		public bool UpperCaseNames = false;

		[Header("Fallback scoreboard if the `Shared Scoreboard` prefab didn't got added")]
		public SharedScoreboard FallbackScoreboard;

		private SharedScoreboard _scoreboardReference;

		void Start()
		{
			// If the player forgot to add the "SharedScoreboard" prefab in the scene, we will use the fallback scoreboard system
			// That isn't shared among arcade machines
			if (!GameSettingsInstance.SharedScoreboardPrefab)
			{
				GameSettingsInstance.SharedScoreboardPrefab = FallbackScoreboard;
			}
			else if (FallbackScoreboard != null)
			{
				FallbackScoreboard.gameObject.SetActive(false);
			}

			_scoreboardReference = GameSettingsInstance.SharedScoreboardPrefab;
			ScoreboardWrapper.SetActive(_scoreboardReference);

			if (_scoreboardReference)
			{
				_scoreboardReference.RegisterBehaviour(this);
				RequestScoreboardUpdate();
			}
		}

		private string FormatName(string name)
		{
			if (UpperCaseNames)
				name = name.ToUpper();

			if (name.Length > MaxLengthName)
				name = name.Substring(0, MaxLengthName);

			return name;
		}

		public void RequestScoreboardUpdate()
		{
			if (!_scoreboardReference)
				return;

			DataList ranking = _scoreboardReference.GetRanking();

			if (TextScoreboard)
			{
				string text = "";
				int numberScores = Mathf.Min(ranking.Count, 10);
				for (int scoreIndex = 0; scoreIndex < numberScores; scoreIndex++)
				{
					DataList entry = ranking[scoreIndex].DataList;
					text += $"{FormatName(entry[1].String)} {entry[2].String}\n";
				}
				TextScoreboard.text = text;
			}
			else
			{
				int numberFields = Mathf.Min(Names.Length, Scores.Length);
				for (int fieldIndex = 0; fieldIndex < numberFields; fieldIndex++)
				{
					DataList entry = fieldIndex < ranking.Count ? ranking[fieldIndex].DataList : null;
					Names[fieldIndex].text = entry == null ? "" : FormatName(entry[1].String);
					Scores[fieldIndex].text = entry == null ? "" : entry[2].String;
				}
			}
		}
	}
}
