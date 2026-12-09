
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace myro.arcade
{
	[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
	public class GameSettingsApplier : UdonSharpBehaviour
	{
		public GameSettings GameSettingsInstance;
		public Camera CameraLookingAtGame;
		public MeshRenderer ScreenRenderer;
		public AudioSource Music;

		void Start()
		{
			RenderTexture template = GameSettingsInstance.RenderTextureToUse;
			if (!template)
				template = CameraLookingAtGame.targetTexture;

			if (template)
			{
				RenderTexture displayTexture = template;
				if (!GameSettingsInstance.UseAssignedRenderTextureDirectly)
				{
					RenderTextureDescriptor descriptor = template.descriptor;
					Vector2Int resolution = GameSettingsInstance.RenderTextureResolution;
					if (resolution.x > 0 && resolution.y > 0)
					{
						descriptor.width = resolution.x;
						descriptor.height = resolution.y;
					}

					displayTexture = new RenderTexture(descriptor);
					displayTexture.filterMode = template.filterMode;
					displayTexture.wrapMode = template.wrapMode;
					displayTexture.anisoLevel = template.anisoLevel;
				}

				CameraLookingAtGame.targetTexture = displayTexture;
				Material material = ScreenRenderer.material;
				material.mainTexture = displayTexture;
				string emissionProperty = GameSettingsInstance.ScreenShaderEmissionPropertyName;
				if (!string.IsNullOrEmpty(emissionProperty) && material.HasProperty(emissionProperty))
					material.SetTexture(emissionProperty, displayTexture);
			}
			Music.clip = GameSettingsInstance.Music;
		}
	}
}
