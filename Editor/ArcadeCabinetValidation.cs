using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace myro.arcade
{
	internal static class ArcadeCabinetValidation
	{
		[MenuItem("Tools/MyroP Arcade/Validate Open Scenes")]
		public static void ValidateOpenScenes()
		{
			GameSettingsApplier[] cabinets = Object.FindObjectsOfType<GameSettingsApplier>(true);
			var directTargets = new Dictionary<RenderTexture, GameSettingsApplier>();
			var boardGames = new Dictionary<SharedScoreboard, ArcadeGame>();
			int issues = 0;

			foreach (Trigger trigger in Object.FindObjectsOfType<Trigger>(true))
			{
				if (trigger.MainGameInstance && trigger.Toggleable)
					continue;

				Debug.LogWarning($"MyroP Arcade, {trigger.name}. Assign a game and toggleable root to its proximity trigger.", trigger);
				issues++;
			}

			foreach (GameSettingsApplier cabinet in cabinets)
			{
				GameSettings settings = cabinet.GameSettingsInstance;
				if (!settings || !cabinet.CameraLookingAtGame || !cabinet.ScreenRenderer || !cabinet.Music)
				{
					issues += Warn(cabinet, "Assign game settings, a render camera, a screen renderer, and a music AudioSource.");
					continue;
				}

				RenderTexture target = settings.RenderTextureToUse ? settings.RenderTextureToUse : cabinet.CameraLookingAtGame.targetTexture;
				if (!target)
					issues += Warn(cabinet, "Assign a render texture template to the game settings or camera.");
				else if (settings.UseAssignedRenderTextureDirectly)
				{
					if (directTargets.TryGetValue(target, out GameSettingsApplier other))
						issues += Warn(cabinet, $"This cabinet and {other.name} both render directly into {target.name}.");
					else
						directTargets.Add(target, cabinet);
				}

				if (!cabinet.ScreenRenderer.sharedMaterial)
					issues += Warn(cabinet, "Assign a screen material.");

				Vector2Int resolution = settings.RenderTextureResolution;
				if (resolution.x < 0 || resolution.y < 0 || (resolution.x == 0) != (resolution.y == 0))
					issues += Warn(cabinet, "Set both resolution axes to positive values or leave both at zero.");

				SharedScoreboard board = settings.SharedScoreboardPrefab;
				if (!board)
					continue;

				if (!board.gameObject.scene.IsValid())
					issues += Warn(cabinet, "Assign a scoreboard instance from the scene instead of the prefab asset.");

				ArcadeGame game = settings is MelonGameSettings ? ArcadeGame.Melon : ArcadeGame.HeliCave;
				if (boardGames.TryGetValue(board, out ArcadeGame otherGame) && otherGame != game)
					issues += Warn(cabinet, "Melon and HeliCave must use separate shared scoreboards.");
				else
					boardGames[board] = game;

				if (board.PersistentPersonalBests != ArcadeGame.None && board.PersistentPersonalBests != game)
					issues += Warn(cabinet, "Set the scoreboard's Persistent Personal Bests option to its cabinet's game.");
			}

			Debug.Log($"MyroP Arcade validated {cabinets.Length} cabinet(s) and found {issues} configuration issue(s).");
		}

		private static int Warn(GameSettingsApplier cabinet, string message)
		{
			Debug.LogWarning($"MyroP Arcade, {cabinet.name}. {message}", cabinet);
			return 1;
		}
	}
}
