using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common.Interfaces;

namespace myro.arcade
{
	public enum GameState
	{
		START_SCREEN,
		EXPLANATIONS,
		PLAY,
		PAUSE,
		FINISH
	}

	public class MainGame : UdonSharpBehaviour
	{
		

		public HeliCaveGameSettings GameSettingsInstance;

		//Basically the boundaries of the game, used to determine where stuff needs to be spawned
		public Transform TopBoundary;
		public Transform BottomBoundary;
		public Transform RightBoundary;
		public Transform LeftBoundary;

		public Transform PawnDefaultPosition;


		//Each canvas  used in-game
		public GameObject CanvasPressStart;
		public GameObject CanvasExplanation;
		public GameObject CanvasTimer;
		public GameObject CanvasFinalScore;
		public GameObject CanvasPauseScreen;
		public GameObject CanvasScoreboard;

		//Prefabs that get spawned
		public GameObject PrefabWall;
		private Vector3 _boundingBoxPrefabWall;
		public GameObject PrefabControllable;

		public TextMeshProUGUI ProgressTxt;
		public TextMeshProUGUI ScoreTxt;
		public TextMeshProUGUI FinalScoreTxt;
		public TextMeshProUGUI TimerTxt;

		//SFX
		public AudioClip ClipExplosion;
		public AudioClip ClipJump;
		public AudioClip ClipSelection;
		public AudioSource SoundEffectSource;
		public AudioSource SoundEffectHelicopter;
		public AudioSource Music;

		public GameObject SpawnedWallsWrapper;



		private GameObject[] _spawnedWallsBottom;
		private GameObject[] _spawnedWallsTop;
		private GameObject _spawnedControllable;


		[UdonSynced]
		private GameState _gameState;
		private GameState _gameStateSaved;
		[UdonSynced]
		private int _seed;
		private int _seedSaved;
		private int _currentSeed;

		[UdonSynced]
		private double _startRoundTime;
		[UdonSynced]
		private Vector3 _positionPlayer;
		[UdonSynced]
		private float _currentScore;
		[UdonSynced]
		private float _syncedTimePlayed;
		private bool _gameStarted;

		private double _timePlayed;
		private double _roundTimePlayed;
		private const float OriginalUpdateRate = 60f;
		private const float VerticalAcceleration = 1f / 16f;

		private float _distanceBetweenEachWall;
		private float _currentTraveledDistanceByWall;
		private int _indexLastWall;

		private float _currentDistanceBetweenTopAndBottomWall;
		private float _currentMiddleWallPosition;

		private bool _buttonPressed;
		
		private bool _gameCanBeStarted;
		private float _currentUpSpeed;

		private bool _inputBlocked;
		private bool _hasLocalPlayer;
		private long _shownTimer = long.MinValue;
		private long _shownProgress = -1;
		private long _shownScore = -1;

		private void PrepareGameObjects()
		{
			if (_spawnedControllable)
				return;

			SpawnWalls();
			SpawnPawn();
			InitNextRoundValues();
			ShowCanvas(CanvasPressStart);
		}

		private void ShowCanvas(GameObject canvasToShow)
		{
			CanvasPressStart.SetActive(false);
			CanvasExplanation.SetActive(false);
			CanvasTimer.SetActive(false);
			CanvasFinalScore.SetActive(false);
			CanvasPauseScreen.SetActive(false);

			if (canvasToShow != null)
			{
				canvasToShow.SetActive(true);
			}
		}

		private void SpawnWalls()
		{
			_spawnedWallsBottom = new GameObject[GameSettingsInstance.NumberWalls];
			_spawnedWallsTop = new GameObject[GameSettingsInstance.NumberWalls];

			float direction = (RightBoundary.localPosition - LeftBoundary.localPosition).x;
			_distanceBetweenEachWall = direction / (GameSettingsInstance.NumberWalls - 1);

			for (int i = 0; i < GameSettingsInstance.NumberWalls; i++)
			{
				GameObject objBottom = SpawnWall();
				GameObject objTop = SpawnWall();

				_spawnedWallsBottom[GameSettingsInstance.NumberWalls - i - 1] = objBottom;
				_spawnedWallsTop[GameSettingsInstance.NumberWalls - i - 1] = objTop;

			}
		}

		public void PlayerPickedUpJoystick()
		{
			if (NetworkCalling.InNetworkCall)
				return;

			_hasLocalPlayer = true;
			PrepareGameObjects();
			if (_gameState == GameState.PAUSE && IsLocalPlayerPlaying())
			{
				_gameState = GameState.PLAY;
				SetNewRoundTimer();
				RequestSerialization();
				HandleOnDeserialization();
			}
			else
			{
				Networking.SetOwner(Networking.LocalPlayer, gameObject);
				PrepareResetGame();
			}
		}

		private void SpawnPawn()
		{
			_spawnedControllable = Instantiate(PrefabControllable);
			_spawnedControllable.transform.parent = PawnDefaultPosition.parent;
			_spawnedControllable.transform.localScale = new Vector3(1, 1, 1);
		}

		private void PositionWall(GameObject wall, float positionX, bool shouldScaleToTop)
		{
			if (wall == null)
				return;

			float positionY = _currentDistanceBetweenTopAndBottomWall * (shouldScaleToTop ? 1 : -1) + _currentMiddleWallPosition;

			float requiredHeight = shouldScaleToTop
				? TopBoundary.localPosition.y - positionY
				: positionY - BottomBoundary.localPosition.y;

			wall.transform.localRotation = shouldScaleToTop ? Quaternion.identity : Quaternion.Euler(0, 0, 180);
			wall.transform.localScale = new Vector3(_distanceBetweenEachWall / _boundingBoxPrefabWall.x, requiredHeight / _boundingBoxPrefabWall.y, 1);
			wall.transform.localPosition = new Vector3(positionX, positionY, 0);
		}

		private GameObject SpawnWall()
		{
			GameObject obj = Instantiate(PrefabWall);
			Wall wall = obj.GetComponent<Wall>();
			if (wall)
			{
				wall.MainGameInstance = this;
			}

			obj.transform.parent = SpawnedWallsWrapper.transform;

			if (_boundingBoxPrefabWall == Vector3.zero)
			{
				_boundingBoxPrefabWall = obj.GetComponent<MeshRenderer>().bounds.size;
			}

			return obj;
		}

		private void ResetWallTransforms()
		{
			SetDistanceTopAndBottomWall(1);

			for (int i = 0; i < GameSettingsInstance.NumberWalls; i++)
			{
				GameObject wallBottom = _spawnedWallsBottom[GameSettingsInstance.NumberWalls - i - 1];
				GameObject wallTop = _spawnedWallsTop[GameSettingsInstance.NumberWalls - i - 1];
				
				PositionWall(wallBottom	, RightBoundary.transform.localPosition.x - _distanceBetweenEachWall * i, false);
				PositionWall(wallTop	, RightBoundary.transform.localPosition.x - _distanceBetweenEachWall * i, true);
			}
		}

		private void SetDistanceTopAndBottomWall(float heightPercentage)
		{
			_currentDistanceBetweenTopAndBottomWall = 0.5f + heightPercentage * (TopBoundary.localPosition - BottomBoundary.localPosition).y / 5f;
		}

		public override void OnDeserialization()
		{
			HandleOnDeserialization();
		}

		private void HandleOnDeserialization()
		{
			if (!_isPlayerInArea && !HasLocalGame())
				return;

			PrepareGameObjects();
			CanvasScoreboard.SetActive(_gameState == GameState.START_SCREEN 
				|| _gameState == GameState.PAUSE
				|| _gameState == GameState.FINISH);

			if (_gameState == GameState.START_SCREEN)
			{
				ResetGame();
				if (_gameStateSaved != _gameState)
				{
					PlaySelectSound();
				}
			}
			else if (_gameState == GameState.EXPLANATIONS)
			{
				ShowCanvas(CanvasExplanation);
				PlaySelectSound();
			}
			else if (_gameState == GameState.PLAY)
			{
				if (_gameStateSaved != _gameState)
				{
					PlaySelectSound();
					PlayMusic(true);
					ShowCanvas(CanvasTimer);
				}

				if (_seed != _seedSaved)
				{
					_currentSeed = _seed;
					_seedSaved = _seed;
				}

				if (Networking.GetServerTimeInSeconds() < _startRoundTime && _gameStateSaved != GameState.PAUSE)
				{
					InitNextRoundValues();
				}
			}
			else if (_gameState == GameState.PAUSE && _gameStateSaved != _gameState)
			{
				ShowCanvas(CanvasPauseScreen);
				PlaySelectSound();
				PlayMusic(false);
				SoundEffectHelicopter.gameObject.SetActive(false);
				_gameStarted = false;
			}
			else if (_gameState == GameState.FINISH)
			{
				PlayMusic(false);
				ShowCanvas(CanvasFinalScore);
				FinalScoreTxt.text = ((long) _currentScore).ToString();
				InitNextRoundValues();

			}
			_gameStateSaved = _gameState;
		}

		public void ResetIfOwner()
		{
			if (IsLocalPlayerPlaying() && !NetworkCalling.InNetworkCall)
			{
				PrepareResetGame();
			}
		}
		private void ResetGame()
		{
			InitNextRoundValues();
			ShowCanvas(CanvasPressStart);
			_timePlayed = 0;
			_currentScore = 0;
			_syncedTimePlayed = 0;
			_startRoundTime = 0;
			Music.gameObject.SetActive(false);
			_inputBlocked = false;
		}

		/// <summary>
		/// Reset values between each round, doesn't fully reset the game
		/// </summary>
		private void InitNextRoundValues()
		{
			_currentMiddleWallPosition = RightBoundary.transform.localPosition.y;

			ResetWallTransforms();

			_buttonPressed = false;
			_currentTraveledDistanceByWall = _distanceBetweenEachWall / 2;
			_indexLastWall = GameSettingsInstance.NumberWalls - 1;
			_currentUpSpeed = 0;
			_spawnedControllable.transform.localRotation = Quaternion.Euler(new Vector3(0, 0, 0));
			_spawnedControllable.transform.localPosition = PawnDefaultPosition.localPosition;
			_gameStarted = false;
			_shownTimer = long.MinValue;
			SoundEffectHelicopter.gameObject.SetActive(false);
		}

		public void PrepareResetGame()
		{
			if (!IsLocalPlayerPlaying() || NetworkCalling.InNetworkCall)
				return;

			_gameState = 0;
			RequestSerialization();
			HandleOnDeserialization();
		}

		public void PlayerDroppedJoystick()
		{
			if (NetworkCalling.InNetworkCall)
				return;

			_hasLocalPlayer = false;
			if (!Networking.IsOwner(gameObject))
				return;

			if (_gameState == GameState.PLAY)
			{
				_gameState = GameState.PAUSE;
			}
			else
			{
				PrepareResetGame();
			}
			RequestSerialization();
			HandleOnDeserialization();
		}

		private int GetNextSeed()
		{
			return Random.Range((int)0, (int)0xFFFFFF);
		}

		public void OnPress()
		{
			if (_inputBlocked || !_hasLocalPlayer || !Networking.IsOwner(gameObject) || NetworkCalling.InNetworkCall)
			{
				return;
			}

			switch (_gameState)
			{
				case GameState.PLAY:
				{
					_buttonPressed = true;
					break;
				}
				default:
				{
					if (_gameState == GameState.START_SCREEN)
					{
						_gameState = GameState.EXPLANATIONS;
					}
					else if (_gameState == GameState.EXPLANATIONS)
					{
						_gameState = GameState.PLAY;
					}

					if (_gameState == GameState.PLAY)
					{
						InitNewRound();
					}
					else if (_gameState == GameState.FINISH)
					{
						_gameState = GameState.START_SCREEN;
					}
					RequestSerialization();
					HandleOnDeserialization();
					break;
				}
			};
		}

		bool _isPlayerInArea;
		public void OnPlayerEnteredArea()
		{
			_isPlayerInArea = true;
			if (!HasLocalGame())
				_gameStateSaved = (GameState)(-1);
			HandleOnDeserialization();
			if (HasLocalGame())
			{
				PlayMusic(true);
				SoundEffectHelicopter.gameObject.SetActive(_gameStarted);
			}
		}

		public void OnPlayerExitedArea()
		{
			_isPlayerInArea = false;
			PlayMusic(false);
			SoundEffectHelicopter.gameObject.SetActive(false);
		}

		public bool HasLocalGame()
		{
			return _hasLocalPlayer && _gameState == GameState.PLAY && Networking.IsOwner(gameObject);
		}

		public override void OnOwnershipTransferred(VRCPlayerApi player)
		{
			if (!player.isLocal)
			{
				_hasLocalPlayer = false;
				_buttonPressed = false;
				return;
			}

			SendCustomEventDelayedFrames(nameof(_RecoverAbandonedGame), 1);
		}

		public void _RecoverAbandonedGame()
		{
			if (Networking.IsOwner(gameObject) && !_hasLocalPlayer
				&& (_gameState == GameState.PLAY || _gameState == GameState.PAUSE || _gameState == GameState.EXPLANATIONS))
				PrepareResetGame();
		}

		public void SyncPlayer()
		{
			if (HasLocalGame() && _gameStarted)
			{
				_positionPlayer = _spawnedControllable.transform.localPosition;
				_syncedTimePlayed = (float)_timePlayed;
				RequestSerialization();
				SendCustomEventDelayedSeconds(nameof(SyncPlayer), 0.2f);
			}
		}
		private void InitNewRound()
		{
			SetNewRoundTimer();
			while (_seed == _seedSaved)
			{
				_seed = GetNextSeed();
			}
			RequestSerialization();
			HandleOnDeserialization();
		}

		private void SetNewRoundTimer()
		{
			_roundTimePlayed = 0;
			_shownTimer = long.MinValue;
			_startRoundTime = Networking.GetServerTimeInSeconds() + 4.0f;
		}

		public void OnRelease()
		{
			if (!NetworkCalling.InNetworkCall)
				_buttonPressed = false;
		}

		private int GetIndexFirstWall()
		{
			return _indexLastWall + 1 >= GameSettingsInstance.NumberWalls ? 0 : _indexLastWall + 1;
		}

		private void UpdateMiddleBonePosition()
		{
			if (_gameStarted)
			{
				// Advance a cabinet-local seed so wall generation doesn't change Unity's shared random state.
				_currentSeed = (int)((_currentSeed * 1664525L + 1013904223L) & 0xffffffL);
				float newDirection = _currentSeed * (1.4f / 0xffffff) - 0.7f;
				_currentMiddleWallPosition +=  newDirection;

				if (_currentMiddleWallPosition + _currentDistanceBetweenTopAndBottomWall > TopBoundary.localPosition.y || _currentMiddleWallPosition - _currentDistanceBetweenTopAndBottomWall < BottomBoundary.localPosition.y)
				{
					_currentMiddleWallPosition -= 2 * newDirection;
				}

			}
		}

		private bool IsLocalPlayerPlaying()
		{
			return Networking.IsOwner(gameObject);
		}

		private void UpdateIngameUI()
		{
			if (_gameState == GameState.PLAY)
			{
				if (!_gameStarted)
				{
					long remainingTime = (long)(_startRoundTime - Networking.GetServerTimeInSeconds());
					if (_shownTimer != remainingTime)
					{
						_shownTimer = remainingTime;
						TimerTxt.text = remainingTime <= 0 ? "GO!" : remainingTime.ToString();
					}
				}

				if (GameSettingsInstance.GameDuration != 0)
				{
					double timePlayed = HasLocalGame() ? _timePlayed : _syncedTimePlayed;
					long progress = (long)(timePlayed * 100.0f / GameSettingsInstance.GameDuration);
					if (_shownProgress != progress)
					{
						_shownProgress = progress;
						ProgressTxt.text = $"Progress : {progress}%";
					}
				}
				long score = (long)_currentScore;
				if (_shownScore != score)
				{
					_shownScore = score;
					ScoreTxt.text = score.ToString("D14");
				}
			}
		}

		private void Update()
		{
			if (_gameState == GameState.PLAY && _isPlayerInArea)
				UpdateIngameUI();
		}

		private void FixedUpdate()
		{
			if (_gameState != GameState.PLAY || (!_isPlayerInArea && !HasLocalGame()))
			{
				return;
			}

			if (!_gameStarted && Networking.GetServerTimeInSeconds() > _startRoundTime)
			{
				_gameStarted = true;
				TimerTxt.text = "";
				if (IsLocalPlayerPlaying())
				{
					SyncPlayer();
				}
				SoundEffectHelicopter.gameObject.SetActive(_isPlayerInArea);
			}

			if (!_gameStarted)
			{
				return;
			}

			float step = Time.fixedDeltaTime;
			int duration = GameSettingsInstance.GameDuration;
			bool localPlayer = _hasLocalPlayer && IsLocalPlayerPlaying();
			if (localPlayer && duration > 0)
				step = Mathf.Min(step, (float)(duration - _timePlayed));

			if (localPlayer)
			{
				_timePlayed += step;
				_roundTimePlayed += step;
			}
			double roundAge = localPlayer ? _roundTimePlayed : Networking.GetServerTimeInSeconds() - _startRoundTime;
			SetDistanceTopAndBottomWall(duration > 0 ? 1f - Mathf.Clamp01((float)roundAge / duration) : 1f);

			if (localPlayer)
			{
				// Integrate round age while matching the original 60 FPS score scale.
				float scoringAge = (float)roundAge - step * 0.5f + 0.5f / OriginalUpdateRate;
				_currentScore += scoringAge * step * OriginalUpdateRate;

				if (duration > 0 && _timePlayed >= duration)
				{
					PublishFinishedScore((long)_currentScore);
					_gameState = GameState.FINISH;
					_inputBlocked = true;
					SendCustomEventDelayedSeconds(nameof(UnlockControls), 2.0f);
					RequestSerialization();
					HandleOnDeserialization();
					return;
				}

				// Match the original displacement at 60 FPS and use the mean speed during each physics step.
				float acceleration = _buttonPressed ? VerticalAcceleration : -VerticalAcceleration;
				float nextSpeed = _currentUpSpeed + acceleration * step;
				float meanSpeed = (_currentUpSpeed + nextSpeed - acceleration / OriginalUpdateRate) * 0.5f;
				_spawnedControllable.transform.localPosition += new Vector3(0, meanSpeed * step * OriginalUpdateRate, 0);
				_currentUpSpeed = nextSpeed;

				SoundEffectHelicopter.pitch = Mathf.Clamp((_currentUpSpeed + 1) + _currentUpSpeed * 20, 0.2f, 1.8f);

			}
			else
			{
				_spawnedControllable.transform.localPosition = _positionPlayer;
			}
				
			//Moving the walls
			float direction = -step;
			int startPosition = GetIndexFirstWall();

			for (int i = 0; i < GameSettingsInstance.NumberWalls; i++)
			{
				int indexToUse = i + startPosition >= GameSettingsInstance.NumberWalls ? (i + startPosition) - GameSettingsInstance.NumberWalls : i + startPosition;
				
				GameObject objBottom = _spawnedWallsBottom[indexToUse];
				GameObject objTop = _spawnedWallsTop[indexToUse];

				objBottom.transform.localPosition += Vector3.right * direction;
				objTop.transform.localPosition += Vector3.right * direction;
			}

			_currentTraveledDistanceByWall += -direction;
			MoveFirstWallToLast();
		}

		private SharedScoreboard FindScoreboard()
		{
			SharedScoreboard board = GameSettingsInstance.SharedScoreboardPrefab;
			return board ? board : GetComponentInChildren<SharedScoreboard>(true);
		}

		private void PublishFinishedScore(long score)
		{
			SharedScoreboard board = FindScoreboard();
			if (!board)
				return;

			if (board.PersistentPersonalBests != ArcadeGame.None)
				board.SaveLocalBest(ArcadeGame.HeliCave, score);
			else
				SendCustomNetworkEvent(NetworkEventTarget.All, nameof(SubmitFinishedRun), score, Networking.GetNetworkDateTime().Ticks);
		}

		[NetworkCallable(maxEventsPerSecond: 2)]
		public void SubmitFinishedRun(long score, long finishedAt)
		{
			SharedScoreboard board = FindScoreboard();
			if (board)
				board.RecordFinishedRun(gameObject, score, finishedAt);
		}

		private void MoveFirstWallToLast()
		{
			while (_currentTraveledDistanceByWall >= _distanceBetweenEachWall)
			{
				UpdateMiddleBonePosition();
				int indexFirstWall = GetIndexFirstWall();

				//First wall will be placed behing last wall
				PositionWall(_spawnedWallsBottom[indexFirstWall], _spawnedWallsBottom[_indexLastWall].transform.localPosition.x + _distanceBetweenEachWall, false);
				PositionWall(_spawnedWallsTop[indexFirstWall], _spawnedWallsTop[_indexLastWall].transform.localPosition.x + _distanceBetweenEachWall, true);

				_currentTraveledDistanceByWall -= _distanceBetweenEachWall;

				//start and end position has changed, so we move them
				_indexLastWall++;
				if (_indexLastWall >= GameSettingsInstance.NumberWalls)
				{
					_indexLastWall = 0;
				}
			}
		}

		public void Crashed()
		{
			if (HasLocalGame() && _gameStarted && !NetworkCalling.InNetworkCall)
			{
				InitNewRound();

				RequestSerialization();
				HandleOnDeserialization();
				SendCustomNetworkEvent(VRC.Udon.Common.Interfaces.NetworkEventTarget.All, nameof(PlayExplosionSound));
			}
		}

		public void PlayJumpSound()
		{
			if (!_isPlayerInArea)
				return;

			SoundEffectSource.clip = ClipJump;
			SoundEffectSource.Play();
		}

		public void PlaySelectSound()
		{
			if (!_isPlayerInArea)
				return;

			SoundEffectSource.clip = ClipSelection;
			SoundEffectSource.Play();
		}

		public void PlayMusic(bool shouldPlayMusic)
		{
			Music.gameObject.SetActive(shouldPlayMusic && _isPlayerInArea);
		}

		public void PlayExplosionSound()
		{
			if (!_isPlayerInArea)
				return;

			SoundEffectSource.clip = ClipExplosion;
			SoundEffectSource.Play();
		}

		public void UnlockControls()
		{
			_inputBlocked = false;
		}
	}
}
