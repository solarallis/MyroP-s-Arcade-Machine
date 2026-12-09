
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace myro.arcade
{
	[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
	public class GameSettings : UdonSharpBehaviour
	{
		[Tooltip("Template for this cabinet's screen. Its resolution is used unless you set a resolution below.")]
		public RenderTexture RenderTextureToUse;
		[Tooltip("Leave either axis at zero to use the template's resolution.")]
		public Vector2Int RenderTextureResolution;
		[Tooltip("Use the assigned asset directly for setups that intentionally share an external render texture.")]
		public bool UseAssignedRenderTextureDirectly;
		public string ScreenShaderEmissionPropertyName = "_EmissionMap";
		public SharedScoreboard SharedScoreboardPrefab;
		public AudioClip Music;
	}
}
