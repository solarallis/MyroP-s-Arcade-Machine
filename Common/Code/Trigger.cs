
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace myro.arcade
{
	[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
	public class Trigger : UdonSharpBehaviour
	{
		public UdonSharpBehaviour MainGameInstance;
		public Joystick JoystickInstance;
		public GameObject Toggleable;
		private MelonGameLoop _melonGame;
		private MainGame _heliGame;
		private Camera _camera;
		private bool _cameraEnabled;
		private bool _inArea;
		private bool _waitingForGameEnd;

		void Start()
		{
			_melonGame = MainGameInstance.GetComponent<MelonGameLoop>();
			_heliGame = MainGameInstance.GetComponent<MainGame>();
			_camera = Toggleable.GetComponentInChildren<Camera>(true);
			_cameraEnabled = _camera != null && _camera.enabled;
			Toggleable.SetActive(false);
		}

		public override void OnPlayerTriggerEnter(VRCPlayerApi player)
		{
			if (player.isLocal)
			{
				_inArea = true;
				Toggleable.SetActive(true);
				if (_camera)
					_camera.enabled = _cameraEnabled;
				MainGameInstance.SendCustomEvent("OnPlayerEnteredArea");
			}
		}

		public override void OnPlayerTriggerExit(VRCPlayerApi player)
		{
			if (player.isLocal)
			{
				_inArea = false;
				MainGameInstance.SendCustomEvent("OnPlayerExitedArea");
				if (_camera)
					_camera.enabled = false;
				ApplyIdleState();
			}
		}

		private void ApplyIdleState()
		{
			if (_inArea)
				return;

			bool localGame = (_melonGame != null && _melonGame.HasLocalGame()) || (_heliGame != null && _heliGame.HasLocalGame());
			if (!localGame)
			{
				Toggleable.SetActive(false);
			}
			else if (!_waitingForGameEnd)
			{
				_waitingForGameEnd = true;
				SendCustomEventDelayedSeconds(nameof(_CheckIdleState), 0.5f);
			}
		}

		public void _CheckIdleState()
		{
			_waitingForGameEnd = false;
			ApplyIdleState();
		}
	}
}
