
using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Data;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common;
using VRC.Udon.Common.Interfaces;

namespace myro.arcade
{
	[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
	public class MelonGameLoop : UdonSharpBehaviour
	{
		public Transform LeftWall;
		public Transform RightWall;
		public Transform Root;
		public Joystick JoystickInstance;

		public Transform DropTransform;
		public Transform DeathZone;
		public GameObject FruitPrefab;
		public GameObject GameOverMessage;
		public MelonGameSettings MelonGameSettingsInstance;
		public TextMeshProUGUI Score;
		public MeshRenderer NextRankImage;
		public AudioSource Music;

		public AudioSource AudioPlayer;
		public AudioSource ComboPlayer;
		public AudioClip Drop;
		public AudioClip Collision;
		public AudioClip Combo;

		private Fruit _currentFruit;
		private DataList _instantiatedFruits = new DataList();
		private bool _localSession;
		private bool _syncScheduled;
		private bool _finishRetryScheduled;
		private int _nextFruitId;

		private DataDictionary _spectatorFruits = new DataDictionary();
		private int[] _displayedIds = new int[0];
		private Fruit[] _displayedFruits = new Fruit[0];
		private Vector3[] _interpolationPositions = new Vector3[0];
		private Quaternion[] _interpolationRotations = new Quaternion[0];
		private int _displayedGeneration = -1;
		private float _lastSnapshotTime;
		private float _interpolationDuration;
		private bool _interpolating;

		private const float SYNCING_RATE = 0.2f;
		private int _combo;

		[UdonSynced]
		private bool _joystickGrabbed;

		[UdonSynced]
		private GameState _gameState = GameState.FINISH;

		[UdonSynced]
		private int _score;

		[UdonSynced]
		private short _nextRank;

		[UdonSynced]
		private int _gameGeneration;

		[UdonSynced]
		private int[] _fruitIds = new int[0];

		[UdonSynced]
		private Vector3[] _positionFruits = new Vector3[0];

		[UdonSynced]
		private Quaternion[] _rotationFruits = new Quaternion[0];

		[UdonSynced]
		private short[] _rankFruits = new short[0];

		void Start()
		{
			UpdateUI();
		}

		private short UpdateNextFruitViewAndReturnCurrentRank()
		{
			short newRank = _nextRank;
			_nextRank = (short)Random.Range(0, 5);

			UpdateNextRankImage();

			return newRank;
		}

		private Vector3 GetCursorPosition()
		{
			float ratioX = JoystickInstance.GetPositionXRatio();
			float radiusFruit = 0;
			if (_currentFruit)
				radiusFruit = _currentFruit.transform.localScale.x / 2.0f + 0.01f; //We add a little threshold at the end
			Vector3 left = new Vector3(LeftWall.localPosition.x + radiusFruit, LeftWall.localPosition.y, LeftWall.localPosition.z);
			Vector3 right = new Vector3(RightWall.localPosition.x - radiusFruit, RightWall.localPosition.y, RightWall.localPosition.z);
			return Vector3.Lerp(left, right, ratioX);
		}

		public GameState GetGameState()
		{
			return _gameState;
		}

		public bool HasLocalGame()
		{
			return _localSession && _gameState == GameState.PLAY && Networking.IsOwner(gameObject);
		}

		public void NewFruit()
		{
			short rank = UpdateNextFruitViewAndReturnCurrentRank();
			_currentFruit = InstantiateNewFruitAt(rank, false);
			_currentFruit.transform.localPosition = GetCursorPosition();
			_currentFruit.enabled = false;
		}


		public void SetTextureOffset(Material mat, int rank)
		{
			mat.SetTextureOffset("_MainTex", new Vector2((rank % 4) / 4.0f, (rank / 4) / 4.0f));
		}

		private void StartGame()
		{
			if (!Networking.IsOwner(gameObject))
				return;

			ClearLocalFruits();
			ClearSpectatorFruits();
			_localSession = true;
			_gameGeneration++;
			_nextFruitId = 0;
			_score = 0;
			_gameState = GameState.PLAY;
			NewFruit();
			RequestSerialization();
			ScheduleSync();
			UpdateUIState();
			if (_isPlayerInArea)
				Music.Play();
		}

		private void ClearLocalFruits()
		{
			for (int i = 0; i < _instantiatedFruits.Count; i++)
			{
				Fruit fruit = (Fruit)_instantiatedFruits[i].Reference;
				if (fruit)
				{
					fruit.gameObject.SetActive(false);
					Destroy(fruit.gameObject);
				}
			}
			_instantiatedFruits.Clear();
			_currentFruit = null;
		}

		public void AddToScore(int points)
		{
			_score += points;
			UpdateScore();
		}

		#region Events and syncing

		private void ScheduleSync()
		{
			if (_syncScheduled)
				return;

			_syncScheduled = true;
			SendCustomEventDelayedSeconds(nameof(_SyncingLoop), SYNCING_RATE);
		}

		public void _SyncingLoop()
		{
			_syncScheduled = false;
			if (_localSession && _gameState == GameState.PLAY && Networking.IsOwner(gameObject))
			{
				RequestSerialization();
				ScheduleSync();
			}
		}

		public override void OnPreSerialization()
		{
			if (!_localSession)
				return;

			for (int i = _instantiatedFruits.Count - 1; i >= 0; i--)
			{
				Fruit fruit = (Fruit)_instantiatedFruits[i].Reference;
				if (!fruit)
					_instantiatedFruits.RemoveAt(i);
			}
			int length = _instantiatedFruits.Count;
			if (_fruitIds.Length != length)
			{
				_fruitIds = new int[length];
				_positionFruits = new Vector3[length];
				_rotationFruits = new Quaternion[length];
				_rankFruits = new short[length];
			}

			for (int i = 0; i < length; i++)
			{
				Fruit fruit = (Fruit)_instantiatedFruits[i].Reference;
				_fruitIds[i] = fruit.SnapshotId;
				_positionFruits[i] = fruit.transform.localPosition;
				_rotationFruits[i] = fruit.transform.localRotation;
				_rankFruits[i] = fruit.GetRank();
			}
		}

		public override void OnPostSerialization(SerializationResult result)
		{
			if (!result.success && _gameState == GameState.FINISH && !_finishRetryScheduled && Networking.IsOwner(gameObject))
			{
				_finishRetryScheduled = true;
				SendCustomEventDelayedSeconds(nameof(_RetryFinishSync), 1f);
			}
		}

		public void _RetryFinishSync()
		{
			_finishRetryScheduled = false;
			if (_gameState == GameState.FINISH && Networking.IsOwner(gameObject))
				RequestSerialization();
		}

		/// <summary>
		/// This event is called from the Joystick script
		/// </summary>
		public void PlayerPickedUpJoystick()
		{
			if (NetworkCalling.InNetworkCall)
				return;

			if (!Networking.IsOwner(gameObject))
			{
				Networking.SetOwner(Networking.LocalPlayer, gameObject);
				StartGame();
			}
			if (!Networking.IsOwner(gameObject))
				return;

			_joystickGrabbed = true;
			RequestSerialization();
		}

		/// <summary>
		/// This event is called from the Joystick script
		/// </summary>
		public void PlayerDroppedJoystick()
		{
			if (NetworkCalling.InNetworkCall || !Networking.IsOwner(gameObject))
				return;

			_joystickGrabbed = false;
			RequestSerialization();
		}

		bool _isPlayerInArea;
		public void OnPlayerEnteredArea()
		{
			_isPlayerInArea = true;
			if (!_localSession)
				ApplySpectatorSnapshot(true);
			else if (_gameState == GameState.PLAY && !Music.isPlaying)
				Music.Play();
		}

		public void OnPlayerExitedArea()
		{
			_isPlayerInArea = false;
			_interpolating = false;
			Music.Stop();
		}

		public override void OnOwnershipTransferred(VRCPlayerApi player)
		{
			if (player.isLocal)
			{
				SendCustomEventDelayedFrames(nameof(_RecoverAbandonedGame), 1);
			}
			else
			{
				_localSession = false;
				ClearLocalFruits();
				ApplySpectatorSnapshot(true);
			}
		}

		public void _RecoverAbandonedGame()
		{
			if (!Networking.IsOwner(gameObject) || _localSession)
				return;

			_joystickGrabbed = false;
			if (_gameState == GameState.PLAY)
			{
				_gameState = GameState.FINISH;
				_score = 0;
				_gameGeneration++;
				_fruitIds = new int[0];
				_positionFruits = new Vector3[0];
				_rotationFruits = new Quaternion[0];
				_rankFruits = new short[0];
				ApplySpectatorSnapshot(true);
			}
			RequestSerialization();
		}

		public void OnPress()
		{
			if (!Networking.IsOwner(gameObject) || !_joystickGrabbed || NetworkCalling.InNetworkCall)
				return;

			if (_gameState == GameState.PLAY)
			{
				if (_currentFruit != null)
				{
					_currentFruit.enabled = true;
					_currentFruit.DropFruit();
					_currentFruit = null;
					_combo = 0;
					SendCustomNetworkEvent(VRC.Udon.Common.Interfaces.NetworkEventTarget.All, nameof(PlayDropAudio));
				}
			}
			else
			{
				StartGame();
			}
		}

		public void OnResetPressed()
		{
			if (_joystickGrabbed || NetworkCalling.InNetworkCall)
				return;

			if (!Networking.IsOwner(gameObject))
				Networking.SetOwner(Networking.LocalPlayer, gameObject);

			StartGame();
		}



		public override void OnDeserialization()
		{
			if (!_localSession)
				ApplySpectatorSnapshot(false);
		}

		private void ApplySpectatorSnapshot(bool snap)
		{
			if (!_isPlayerInArea)
				return;

			if (_gameState == GameState.PLAY && !Music.isPlaying)
				Music.Play();
			else if (_gameState == GameState.FINISH && Music.isPlaying)
				Music.Stop();

			UpdateUI();
			_interpolating = false;

			int count = _fruitIds.Length;
			if (_positionFruits.Length != count || _rotationFruits.Length != count || _rankFruits.Length != count)
				return;

			if (_displayedGeneration != _gameGeneration)
			{
				ClearSpectatorFruits();
				_displayedGeneration = _gameGeneration;
				snap = true;
			}

			snap = snap || _gameState != GameState.PLAY;
			float now = Time.time;
			_interpolationDuration = _lastSnapshotTime > 0
				? Mathf.Clamp(now - _lastSnapshotTime, SYNCING_RATE * 0.75f, SYNCING_RATE * 2f)
				: SYNCING_RATE;
			_lastSnapshotTime = now;

			// Both ID arrays are in creation order. Remove views absent from the new sample.
			int next = 0;
			for (int i = 0; i < _displayedIds.Length; i++)
			{
				int id = _displayedIds[i];
				while (next < count && _fruitIds[next] < id)
					next++;

				if (next == count || _fruitIds[next] != id)
				{
					if (_spectatorFruits.TryGetValue(id, out DataToken view))
					{
						Fruit fruit = (Fruit)view.Reference;
						if (fruit)
						{
							fruit.gameObject.SetActive(false);
							Destroy(fruit.gameObject);
						}
					}
					_spectatorFruits.Remove(id);
				}
			}

			if (_displayedIds.Length != count)
			{
				_displayedIds = new int[count];
				_displayedFruits = new Fruit[count];
				_interpolationPositions = new Vector3[count];
				_interpolationRotations = new Quaternion[count];
			}

			for (int i = 0; i < count; i++)
			{
				int id = _fruitIds[i];
				Fruit fruit = null;
				if (_spectatorFruits.TryGetValue(id, out DataToken view))
					fruit = (Fruit)view.Reference;

				if (!fruit)
				{
					fruit = CreateFruit(_rankFruits[i], false);
					fruit.enabled = false;
					fruit.transform.SetLocalPositionAndRotation(_positionFruits[i], _rotationFruits[i]);
					_spectatorFruits[id] = fruit;
				}
				else if (snap)
				{
					fruit.transform.SetLocalPositionAndRotation(_positionFruits[i], _rotationFruits[i]);
				}

				_displayedIds[i] = id;
				_displayedFruits[i] = fruit;
				_interpolationPositions[i] = fruit.transform.localPosition;
				_interpolationRotations[i] = fruit.transform.localRotation;
			}

			_interpolating = !snap && count > 0;
		}

		private void ClearSpectatorFruits()
		{
			for (int i = 0; i < _displayedFruits.Length; i++)
			{
				Fruit fruit = _displayedFruits[i];
				if (fruit)
				{
					fruit.gameObject.SetActive(false);
					Destroy(fruit.gameObject);
				}
			}

			_spectatorFruits.Clear();
			_displayedIds = new int[0];
			_displayedFruits = new Fruit[0];
			_interpolationPositions = new Vector3[0];
			_interpolationRotations = new Quaternion[0];
			_displayedGeneration = -1;
			_lastSnapshotTime = 0;
			_interpolating = false;
		}

		#endregion


		#region UI
		private void UpdateNextRankImage()
		{
			SetTextureOffset(NextRankImage.material, _nextRank);
			float scale = (_nextRank + 1) + 1.0f;
			NextRankImage.transform.localScale = new Vector3(scale, scale, scale);
		}

		private void UpdateScore()
		{
			Score.text = _score.ToString();
		}

		private void UpdateUIState()
		{
			GameOverMessage.SetActive(_gameState == GameState.FINISH);
		}

		private void UpdateUI()
		{
			UpdateScore();
			UpdateUIState();
			UpdateNextRankImage();
		}

		#endregion

		public void GameOver()
		{
			if (_gameState != GameState.PLAY || !_localSession || !Networking.IsOwner(gameObject) || NetworkCalling.InNetworkCall)
				return;

			Music.Stop();

			if (_currentFruit != null)
			{
				DestroyFruit(_currentFruit);
				_currentFruit = null;
			}
			_gameState = GameState.FINISH;

			UpdateUI();

			//pausing all physics
			if (_instantiatedFruits != null)
			{
				for (int i = 0; i < _instantiatedFruits.Count; i++)
				{
					Fruit fruit = (Fruit)_instantiatedFruits[i].Reference;
					if (fruit)
					{
						fruit.RigidbodyInstance.collisionDetectionMode = CollisionDetectionMode.Discrete; //to avoid warnings...
						fruit.RigidbodyInstance.isKinematic = true;
						fruit.enabled = false;
					}
				}
			}

			if (_score > 32)
				PublishFinishedScore(_score);

			RequestSerialization();
		}

		private SharedScoreboard FindScoreboard()
		{
			SharedScoreboard board = MelonGameSettingsInstance.SharedScoreboardPrefab;
			return board ? board : GetComponentInChildren<SharedScoreboard>(true);
		}

		private void PublishFinishedScore(long score)
		{
			SharedScoreboard board = FindScoreboard();
			if (!board)
				return;

			if (board.PersistentPersonalBests != ArcadeGame.None)
				board.SaveLocalBest(ArcadeGame.Melon, score);
			else
				SendCustomNetworkEvent(NetworkEventTarget.All, nameof(SubmitFinishedRun), score, Networking.GetNetworkDateTime().Ticks);
		}

		[NetworkCallable(maxEventsPerSecond: 2)]
		public void SubmitFinishedRun(long score, long finishedAt)
		{
			if (score <= 32)
				return;

			SharedScoreboard board = FindScoreboard();
			if (board)
				board.RecordFinishedRun(gameObject, score, finishedAt);
		}

		public Fruit InstantiateNewFruitAt(short rank, bool isFused)
		{
			Fruit newFruit = CreateFruit(rank, isFused);
			newFruit.SnapshotId = ++_nextFruitId;
			_instantiatedFruits.Add(newFruit);
			AddToScore(1 << rank);
			return newFruit;
		}

		private Fruit CreateFruit(short rank, bool isFused)
		{
			Fruit fruit = Instantiate(FruitPrefab).GetComponent<Fruit>();
			fruit.Construct(Root, this, rank, transform.lossyScale.x, DeathZone.localPosition.y, isFused);
			return fruit;
		}

		internal void DestroyFruit(Fruit anotherFruit)
		{
			_instantiatedFruits.Remove(anotherFruit);
			Destroy(anotherFruit.gameObject);
		}

		private void Update()
		{
			if (_currentFruit != null)
				_currentFruit.transform.localPosition = GetCursorPosition();

			if (!_interpolating)
				return;

			float step = Mathf.Clamp01((Time.time - _lastSnapshotTime) / _interpolationDuration);
			for (int i = 0; i < _displayedFruits.Length; i++)
			{
				Fruit fruit = _displayedFruits[i];
				if (fruit)
				{
					fruit.transform.SetLocalPositionAndRotation(
						Vector3.Lerp(_interpolationPositions[i], _positionFruits[i], step),
						Quaternion.Slerp(_interpolationRotations[i], _rotationFruits[i], step));
				}
			}
			_interpolating = step < 1f;
		}

		public void ReadyForNextFruit()
		{
			NewFruit();
		}

		#region Audio

		public void IncrementComboAndPlayAudio()
		{
			_combo++;
			ComboPlayer.pitch = 1 + _combo / 6.0f;
			SendCustomNetworkEvent(VRC.Udon.Common.Interfaces.NetworkEventTarget.All, nameof(PlayComboAudio));
		}

		public void PlayComboAudio()
		{
			if (!_isPlayerInArea)
				return;

			ComboPlayer.PlayOneShot(Combo);
		}

		public void PlayCollisionAudio()
		{
			if (!_isPlayerInArea)
				return;

			AudioPlayer.PlayOneShot(Collision);
		}

		public void PlayDropAudio()
		{
			if (!_isPlayerInArea)
				return;

			AudioPlayer.PlayOneShot(Drop);
		}
		#endregion
	}
}
