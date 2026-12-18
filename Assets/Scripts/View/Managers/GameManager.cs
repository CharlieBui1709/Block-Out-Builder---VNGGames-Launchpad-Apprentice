using System;
using BlockOut.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace BlockOut.View
{
    /// <summary>
    /// Runs the game: loads the levels, keeps the state (countdown, playing, paused, won, lost) and the clock,
    /// turns a drag into a move, decides the win and the stars, and asks the <see cref="UiManager"/> to show it and the
    /// <see cref="Sfx"/> class to sound it. All the rules of the board live in <see cref="Board"/>; this class only
    /// drives them. It draws nothing itself.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        private enum State { Countdown, Playing, Paused, Won, Lost }


        private enum Axis { None, Horizontal, Vertical }

        private const float AxisThreshold = 0.25f; // in cells
        private const float CountdownSeconds = 3f;
        private const float CautionRatio = 0.3f;   // the share of the time left when the warnings begin
        private const float DangerRatio = 0.1f;

        [SerializeField] private UiManager _ui;

        private LevelData[] _levels;
        private int _levelIndex;
        private Board _board;
        private State _state;
        private float _timeLeft;
        private float _countdown;
        private float _winDelay;
        private int _lastDigit;
        private int _urgency; // 0 plenty of time, 1 caution, 2 danger: so each warning sounds once

        private BlockView _dragView;
        private int _dragPointer;
        private Axis _axis;
        private Vector2 _pressPoint;
        private GridPos _release;
        private GridPos _wanted;

        // What a test or a debugger can read without touching the game.
        public string StateName => _state.ToString();

        public int LevelIndex => _levelIndex;

        public int Moves => _board != null ? _board.MovesCount : 0;

        public int LevelCount => _levels != null ? _levels.Length : 0;

        private void Start()
        {
            if (_ui == null) _ui = FindFirstObjectByType<UiManager>();
            if (_ui == null) _ui = new GameObject("UiManager").AddComponent<UiManager>(); // a scene not prepared in the editor
            _ui.Init(this);
            _ = SfxManager.Instance; // loads the sounds now, so the first one is not late

            // The buttons are wired here, not in the scene, because a saved scene cannot keep listeners.
            _ui.RestartButton.onClick.RemoveAllListeners();
            _ui.RestartButton.onClick.AddListener(() => Pressed(Restart));
            _ui.PauseButton.onClick.RemoveAllListeners();
            _ui.PauseButton.onClick.AddListener(() => Pressed(Pause));

            if (!LoadLevels())
            {
                _state = State.Lost;
                _ui.ToastForever("levels.json is missing or empty");
                return;
            }

            // The menu scene says which level to open on. Opened on its own (in the editor), it starts at level 1.
            StartLevel(Mathf.Clamp(Progress.StartLevel, 0, _levels.Length - 1));
        }

        private static void GoToMenu()
        {
            SceneManager.LoadScene(Progress.MenuScene);
        }

        private bool LoadLevels()
        {
            TextAsset asset = Resources.Load<TextAsset>("levels");
            LevelsFile file = asset != null ? JsonUtility.FromJson<LevelsFile>(asset.text) : null;
            if (file == null || file.levels == null || file.levels.Length == 0) return false;

            _levels = file.levels;
            return true;
        }

        private static void Pressed(Action action)
        {
            Sfx.Play(SfxId.ButtonClick);
            action();
        }

        // ---------- Level ----------

        private void StartLevel(int index)
        {
            CancelDrag();
            _ui.CloseOverlay();
            _levelIndex = index;
            LevelData level = _levels[index];

            try
            {
                _board = new Board(level);
            }
            catch (ArgumentException error)
            {
                Debug.LogError("Level " + level.id + ": " + error.Message);
                _state = State.Lost;
                _ui.ToastForever("Level " + level.id + " has bad data: " + error.Message);
                return;
            }

            _ui.ShowBoard(_board);

            _timeLeft = level.time;
            _countdown = CountdownSeconds;
            _lastDigit = 0;
            _urgency = 0;
            _winDelay = 0f;
            _state = State.Countdown;
            _ui.ClearToast();
            _ui.SetLevel(index, _levels.Length);
            _ui.ShowCountdown();
            RefreshHud();
        }

        private void Restart()
        {
            if (_levels != null) StartLevel(_levelIndex);
        }

        // ---------- Loop ----------

        private void Update()
        {
            if (_state == State.Countdown)
            {
                _countdown -= Time.deltaTime;
                int digit = Mathf.Max(1, Mathf.CeilToInt(_countdown));
                if (digit != _lastDigit)
                {
                    _lastDigit = digit;
                    Sfx.Play(SfxId.CountdownTick);
                }

                _ui.SetCountdown(digit);
                if (_countdown <= 0f)
                {
                    _ui.HideCountdown();
                    Sfx.Play(SfxId.CountdownGo);
                    _state = State.Playing;
                }
            }
            else if (_state == State.Playing)
            {
                _timeLeft -= Time.deltaTime;
                if (_timeLeft <= 0f)
                {
                    _timeLeft = 0f;
                    Lose();
                }

                RefreshHud();
                WarnAboutTime();
            }
            else if (_state == State.Won && _winDelay > 0f)
            {
                _winDelay -= Time.deltaTime;
                if (_winDelay <= 0f) Win();
            }
        }

        private void RefreshHud()
        {
            LevelData level = _levels[_levelIndex];
            _ui.RefreshHud(_timeLeft, level.time, _board.MovesCount, level.par, _state == State.Playing);
        }

        // One warning sound as the time drops below each threshold.
        private void WarnAboutTime()
        {
            float total = _levels[_levelIndex].time;
            float ratio = total > 0f ? _timeLeft / total : 0f;
            int urgency = ratio < DangerRatio ? 2 : ratio < CautionRatio ? 1 : 0;
            if (urgency > _urgency) Sfx.Play(urgency == 2 ? SfxId.TimerDanger : SfxId.TimerCaution);
            _urgency = urgency;
        }

        // ---------- Dragging ----------

        public void BeginDrag(BlockView view, PointerEventData eventData)
        {
            if (_state != State.Playing || _dragView != null) return;
            if (eventData.button != PointerEventData.InputButton.Left) return;

            Block block = _board.GetBlock(view.Id);
            if (block.Exited) return;

            _dragView = view;
            _dragPointer = eventData.pointerId;
            _axis = Axis.None;
            _pressPoint = _ui.ToBoard(eventData);
            _release = _wanted = block.Position;

            view.SetLifted(true);
            _ui.ShowOrigin(block);
            Sfx.Play(SfxId.BlockPick);
        }

        public void ContinueDrag(BlockView view, PointerEventData eventData)
        {
            if (view != _dragView || eventData.pointerId != _dragPointer) return;

            Block block = _board.GetBlock(view.Id);
            Vector2 delta = (_ui.ToBoard(eventData) - _pressPoint) / _ui.CellSize;
            float dx = delta.x;
            float dy = -delta.y; // grid rows grow downwards

            // Straight drags only: pick an axis once, and free it again near the start cell.
            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) < AxisThreshold)
                _axis = Axis.None;
            else if (_axis == Axis.None)
                _axis = Mathf.Abs(dx) >= Mathf.Abs(dy) ? Axis.Horizontal : Axis.Vertical;

            int x = block.Position.X + (_axis == Axis.Horizontal ? Mathf.RoundToInt(dx) : 0);
            int y = block.Position.Y + (_axis == Axis.Vertical ? Mathf.RoundToInt(dy) : 0);

            // The doors sit one cell outside the grid, so a block may be dragged until it is fully outside.
            _wanted = new GridPos(
                Mathf.Clamp(x, -block.Width, _board.Width),
                Mathf.Clamp(y, -block.Height, _board.Height));
            _release = _wanted;

            MoveResult preview = _board.Preview(view.Id, _release);
            view.MoveTo(_ui.BlockCentre(block, preview.Kind == MoveKind.Invalid ? block.Position : preview.To));
        }

        public void EndDrag(BlockView view, PointerEventData eventData)
        {
            if (view != _dragView || eventData.pointerId != _dragPointer) return;

            _dragView = null;
            _ui.HideOrigin();
            view.SetLifted(false);

            Block block = _board.GetBlock(view.Id);
            string stopMessage = _board.IsStoppedByNarrowDoor(view.Id, _release) ? "Too wide" : "Blocked";
            MoveResult result = _board.Drag(view.Id, _release);
            switch (result.Kind)
            {
                case MoveKind.Exited:
                    view.Exit(_ui.BlockCentre(block, result.To));
                    _ui.PulseDoor(block, result.To);
                    Sfx.Play(SfxId.BlockExit);
                    break;
                case MoveKind.Moved:
                    view.MoveTo(_ui.BlockCentre(block, result.To));
                    if (result.To != _wanted)
                    {
                        _ui.Toast(stopMessage); // it slid, then something stopped it short of where it was dragged
                        Sfx.Play(SfxId.BlockBlocked);
                    }
                    else
                    {
                        Sfx.Play(SfxId.BlockDrop);
                    }

                    break;
                case MoveKind.Blocked:
                    view.MoveTo(_ui.BlockCentre(block, result.From));
                    view.Shake();
                    _ui.Toast(stopMessage);
                    Sfx.Play(SfxId.BlockBlocked);
                    break;
                default:
                    view.MoveTo(_ui.BlockCentre(block, block.Position));
                    break;
            }

            RefreshHud();

            if (_board.IsWon)
            {
                _state = State.Won;
                _winDelay = 0.4f; // let the last block leave first
            }
        }

        private void CancelDrag()
        {
            if (_dragView == null) return;

            Block dragged = _board.GetBlock(_dragView.Id);
            _dragView.SetLifted(false);
            _dragView.MoveTo(_ui.BlockCentre(dragged, dragged.Position));
            _dragView = null;
            _ui.HideOrigin();
        }

        // ---------- Pause, loss and win ----------

        private void Pause()
        {
            if (_state != State.Playing) return;

            CancelDrag();
            _state = State.Paused;
            Sfx.Play(SfxId.Pause);
            _ui.ShowPause(Resume, Restart, GoToMenu);
        }

        private void Resume()
        {
            _ui.CloseOverlay();
            _state = State.Playing;
            Sfx.Play(SfxId.Resume);
        }

        private void Lose()
        {
            CancelDrag();
            _state = State.Lost;
            Sfx.Play(SfxId.Lose);
            _ui.ShowLose(_board.ExitedCount, _board.Blocks.Count, Restart);
        }

        private void Win()
        {
            LevelData level = _levels[_levelIndex];
            int moves = _board.MovesCount;
            bool perfect = level.par > 0 && moves <= level.par;

            // Three stars for matching the par, two for up to three moves over it, one for finishing at all.
            int stars = level.par <= 0 || moves <= level.par ? 3 : moves <= level.par + 3 ? 2 : 1;

            Progress.Record(_levelIndex, stars);

            Sfx.Play(SfxId.Win);
            bool hasNext = _levelIndex + 1 < _levels.Length;
            _ui.ShowWin(moves, level.par, Mathf.CeilToInt(_timeLeft), stars, perfect, hasNext,
                hasNext ? (Action)(() => StartLevel(_levelIndex + 1)) : () => StartLevel(0), Restart);
        }
    }
}
