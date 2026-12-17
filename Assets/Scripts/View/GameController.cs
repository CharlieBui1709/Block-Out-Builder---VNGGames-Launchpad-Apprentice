using System;
using System.Collections.Generic;
using BlockOut.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BlockOut.View
{
    /// <summary>
    /// Runs the game: loads levels from data, builds the board, turns drags into moves, keeps the
    /// timer and shows the win and lose screens. All rules live in <see cref="Board"/>.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        private enum State { Countdown, Playing, Paused, Won, Lost }

        private enum Axis { None, Horizontal, Vertical }

        private const float BoardArea = 860f;
        private const float DoorThickness = 0.45f; // in cells
        private const float AxisThreshold = 0.25f; // in cells
        private const float CountdownSeconds = 3f;
        private static readonly Color SymbolTint = new Color(1f, 1f, 1f, 0.78f); // the colour-blind marks

        private LevelData[] _levels;
        private int _levelIndex;
        private Board _board;
        private State _state;
        private float _timeLeft;
        private float _countdown;
        private float _toastLeft;
        private float _winDelay;
        private float _cell;

        private readonly Dictionary<string, BlockView> _views = new Dictionary<string, BlockView>();
        private readonly List<DoorView> _doorViews = new List<DoorView>();
        private int _lastDigit;

        private sealed class DoorView
        {
            public Door Door;
            public Image Image;
        }

        // Fixed screen objects. They are built once in the editor (Tools > Block Out > Build Game Scene)
        // so they show up in the Hierarchy in Edit mode. The board itself is generated from levels.json.
        // The UI is split over four canvases under one "UI" object: BackgroundCanvas, BoardCanvas,
        // HudCanvas (_root) and OverlayCanvas (win, lose and pause cards), drawn in that order.
        [SerializeField] private RectTransform _root;
        [SerializeField] private RectTransform _overlayRoot;
        [SerializeField] private RectTransform _boardRect;
        [SerializeField] private Text _levelText;
        [SerializeField] private Text _movesText;
        [SerializeField] private Text _timerText;
        [SerializeField] private Text _countdownText;
        [SerializeField] private Text _toastText;
        [SerializeField] private Image _timerFill;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _pauseButton;

        private Image _originMark;
        private GameObject _overlay;

        private BlockView _dragView;
        private int _dragPointer;
        private Axis _axis;
        private Vector2 _pressPoint;
        private GridPos _release;
        private GridPos _wanted;

        private void Start()
        {
            if (_root == null) BuildScreen(); // the scene was not prepared in the editor
            if (_overlayRoot == null) _overlayRoot = _root; // a scene saved before the overlay canvas existed
            WireScreen();

            if (!LoadLevels())
            {
                _state = State.Lost;
                _toastText.text = "levels.json is missing or empty";
                _toastLeft = float.MaxValue;
                return;
            }

            StartLevel(0);
        }

        private bool LoadLevels()
        {
            TextAsset asset = Resources.Load<TextAsset>("levels");
            LevelsFile file = asset != null ? JsonUtility.FromJson<LevelsFile>(asset.text) : null;
            if (file == null || file.levels == null || file.levels.Length == 0) return false;

            _levels = file.levels;
            return true;
        }

        // Things a saved scene cannot keep: button listeners and the default input actions.
        private void WireScreen()
        {
            _restartButton.onClick.RemoveAllListeners();
            _restartButton.onClick.AddListener(Restart);
            _pauseButton.onClick.RemoveAllListeners();
            _pauseButton.onClick.AddListener(Pause);

            ApplySkin();

            var module = FindAnyObjectByType<InputSystemUIInputModule>();
            if (module != null && module.actionsAsset == null) module.AssignDefaultActions();
        }

        // Puts the hand-drawn art on the fixed screen objects. It runs in the editor when the scene is
        // built and again at start-up, so it must be safe to run twice.
        private void ApplySkin()
        {
            Sprite buttonArt = Skin.Find("button");
            foreach (Button button in new[] { _restartButton, _pauseButton })
            {
                var image = (Image)button.targetGraphic;
                image.sprite = buttonArt != null ? buttonArt : Sprites.Rounded;
                image.type = Image.Type.Sliced;
                image.color = Palette.Frame; // the art is plain white, so the game tints it
            }

            // The saved scene's buttons predate the flat shadow and the press animation, so add them here.
            UiFactory.StyleButton(_restartButton);
            UiFactory.StyleButton(_pauseButton);
            ApplyIcon(_restartButton, "icon_restart");
            ApplyIcon(_pauseButton, "icon_pause");

            UiFactory.AddOutline(_levelText);
            UiFactory.AddOutline(_movesText);
            UiFactory.AddOutline(_timerText);

            // Optional pill behind the timer, only when the art exists.
            Sprite pill = Skin.Find("pill");
            if (pill != null && _root.Find("TimerPill") == null)
            {
                Image back = UiFactory.Box("TimerPill", _root, Palette.Panel, pill);
                UiFactory.Place(back.rectTransform, _timerText.rectTransform.anchoredPosition, new Vector2(320f, 110f));
                back.transform.SetSiblingIndex(_timerText.transform.GetSiblingIndex()); // behind the timer text
            }
        }

        // Swaps a button's word for a picture when the art exists. Without it the word stays.
        private static void ApplyIcon(Button button, string skinName)
        {
            Sprite icon = Skin.Find(skinName);
            if (icon == null || button.transform.Find("Icon") != null) return;

            Text label = button.GetComponentInChildren<Text>();
            if (label != null) label.text = "";

            Image image = UiFactory.Box("Icon", button.transform, Color.white, icon);
            float size = ((RectTransform)button.transform).sizeDelta.y * 0.7f;
            UiFactory.Place(image.rectTransform, Vector2.zero, Vector2.one * size);
        }

        // ---------- Level ----------

        private void StartLevel(int index)
        {
            CancelDrag();
            CloseOverlay();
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
                _toastText.text = "Level " + level.id + " has bad data: " + error.Message;
                _toastLeft = float.MaxValue;
                return;
            }

            BuildBoard();

            _timeLeft = level.time;
            _countdown = CountdownSeconds;
            _lastDigit = 0;
            _timerText.rectTransform.localScale = Vector3.one;
            _winDelay = 0f;
            _toastLeft = 0f;
            _state = State.Countdown;
            _levelText.text = "Level " + (index + 1) + "/" + _levels.Length;
            _countdownText.gameObject.SetActive(true);
            RefreshHud();
        }

        private void Restart()
        {
            if (_levels != null) StartLevel(_levelIndex);
        }

        // ---------- Loop ----------

        private void Update()
        {
            if (_toastLeft > 0f)
            {
                _toastLeft -= Time.deltaTime;
                if (_toastLeft <= 0f) _toastText.text = "";
            }

            if (_state == State.Countdown)
            {
                _countdown -= Time.deltaTime;
                int digit = Mathf.Max(1, Mathf.CeilToInt(_countdown));
                RectTransform countdownRect = _countdownText.rectTransform;
                if (digit != _lastDigit)
                {
                    _lastDigit = digit;
                    countdownRect.localScale = Vector3.one * 1.5f; // each number pops, then settles
                }

                _countdownText.text = digit.ToString();
                countdownRect.localScale = Vector3.Lerp(countdownRect.localScale, Vector3.one,
                    1f - Mathf.Exp(-14f * Time.deltaTime));
                if (_countdown <= 0f)
                {
                    _countdownText.gameObject.SetActive(false);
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
            }
            else if (_state == State.Won && _winDelay > 0f)
            {
                _winDelay -= Time.deltaTime;
                if (_winDelay <= 0f) ShowWin();
            }
        }

        private void RefreshHud()
        {
            int seconds = Mathf.CeilToInt(_timeLeft);
            float total = _levels[_levelIndex].time;
            float ratio = total > 0f ? Mathf.Clamp01(_timeLeft / total) : 0f;
            Color color = ratio < 0.1f ? Palette.Danger : ratio < 0.3f ? Palette.Warning : Color.white;

            _timerText.text = (seconds / 60) + ":" + (seconds % 60).ToString("00");
            _timerText.color = color;
            _timerFill.color = color;
            _timerFill.rectTransform.sizeDelta = new Vector2(260f * ratio, 12f);

            // In the last tenth of the time the number beats gently.
            float beat = ratio < 0.1f && _state == State.Playing ? 1f + 0.06f * Mathf.Abs(Mathf.Sin(Time.time * 4f)) : 1f;
            _timerText.rectTransform.localScale = Vector3.one * beat;
            _movesText.text = "Moves " + _board.MovesCount;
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
            _pressPoint = ToBoard(eventData);
            _release = _wanted = block.Position;

            view.SetLifted(true);
            _originMark.rectTransform.anchoredPosition = BlockCentre(block, block.Position);
            _originMark.rectTransform.sizeDelta = new Vector2(block.Width * _cell - 8f, block.Height * _cell - 8f);
            _originMark.gameObject.SetActive(true);
        }

        public void ContinueDrag(BlockView view, PointerEventData eventData)
        {
            if (view != _dragView || eventData.pointerId != _dragPointer) return;

            Block block = _board.GetBlock(view.Id);
            Vector2 delta = (ToBoard(eventData) - _pressPoint) / _cell;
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
            view.MoveTo(BlockCentre(block, preview.Kind == MoveKind.Invalid ? block.Position : preview.To));
        }

        public void EndDrag(BlockView view, PointerEventData eventData)
        {
            if (view != _dragView || eventData.pointerId != _dragPointer) return;

            _dragView = null;
            _originMark.gameObject.SetActive(false);
            view.SetLifted(false);

            Block block = _board.GetBlock(view.Id);
            string stopMessage = _board.IsStoppedByNarrowDoor(view.Id, _release) ? "Too wide" : "Blocked";
            MoveResult result = _board.Drag(view.Id, _release);
            switch (result.Kind)
            {
                case MoveKind.Exited:
                    view.Exit(BlockCentre(block, result.To));
                    PulseDoorFor(block, result.To);
                    break;
                case MoveKind.Moved:
                    view.MoveTo(BlockCentre(block, result.To));
                    if (result.To != _wanted) Toast(stopMessage);
                    break;
                case MoveKind.Blocked:
                    view.MoveTo(BlockCentre(block, result.From));
                    view.Shake();
                    Toast(stopMessage);
                    break;
                default:
                    view.MoveTo(BlockCentre(block, block.Position));
                    break;
            }

            RefreshHud();

            if (_board.IsWon)
            {
                _state = State.Won;
                _winDelay = 0.4f; // let the last block leave first
            }
        }

        // The door a block leaves through gives a short pulse.
        private void PulseDoorFor(Block b, GridPos anchor)
        {
            foreach (GridPos c in b.Cells)
            {
                var p = new GridPos(anchor.X + c.X, anchor.Y + c.Y);
                if (_board.IsInside(p) || !_board.TryGetDoorAt(p, out Door door)) continue;

                foreach (DoorView v in _doorViews)
                {
                    if (v.Door.Side != door.Side || v.Door.From != door.From || v.Door.To != door.To) continue;

                    StartCoroutine(UiTween.Pulse(v.Image.rectTransform, 1.18f, 0.28f));
                    return;
                }
            }
        }

        private void CancelDrag()
        {
            if (_dragView == null) return;

            Block dragged = _board.GetBlock(_dragView.Id);
            _dragView.SetLifted(false);
            _dragView.MoveTo(BlockCentre(dragged, dragged.Position));
            _dragView = null;
            _originMark.gameObject.SetActive(false);
        }

        private Vector2 ToBoard(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _boardRect, eventData.position, eventData.pressEventCamera, out Vector2 local);
            return local;
        }

        private Vector2 CellCentre(GridPos p)
        {
            return new Vector2(
                (p.X - (_board.Width - 1) * 0.5f) * _cell,
                ((_board.Height - 1) * 0.5f - p.Y) * _cell);
        }

        // Where the middle of a block's bounding box is when its top-left corner is at the given cell.
        private Vector2 BlockCentre(Block b, GridPos anchor)
        {
            return new Vector2(
                (anchor.X + (b.Width - 1) * 0.5f - (_board.Width - 1) * 0.5f) * _cell,
                ((_board.Height - 1) * 0.5f - (anchor.Y + (b.Height - 1) * 0.5f)) * _cell);
        }

        // Where a cell of a block sits relative to the middle of its bounding box.
        private Vector2 LocalCentre(Block b, GridPos cell)
        {
            return new Vector2(
                (cell.X - (b.Width - 1) * 0.5f) * _cell,
                ((b.Height - 1) * 0.5f - cell.Y) * _cell);
        }

        // ---------- Screens ----------

        private void Toast(string message)
        {
            _toastText.text = message;
            _toastLeft = 1.2f;
        }

        private void Pause()
        {
            if (_state != State.Playing) return;

            CancelDrag();
            _state = State.Paused;
            ShowOverlay("Paused", "", "Resume", () =>
            {
                CloseOverlay();
                _state = State.Playing;
            }, "Restart", Restart);
        }

        private void Lose()
        {
            CancelDrag();
            _state = State.Lost;
            int left = 0;
            foreach (Block b in _board.Blocks)
                if (!b.Exited) left++;

            ShowOverlay("Time's up", left + (left == 1 ? " block is" : " blocks are") + " still on the board.",
                "Retry", Restart, null, null);
        }

        private void ShowWin()
        {
            LevelData level = _levels[_levelIndex];
            int moves = _board.MovesCount;
            int timeLeft = Mathf.CeilToInt(_timeLeft);
            bool perfect = level.par > 0 && moves <= level.par;

            // The move count climbs up from 0 when the card appears.
            string Detail(int shownMoves) =>
                "Moves: " + shownMoves + (level.par > 0 ? "  (par " + level.par + ")" : "") +
                "\nTime left: " + timeLeft + "s";

            Text detail;
            if (_levelIndex + 1 < _levels.Length)
                detail = ShowOverlay(perfect ? "Perfect!" : "Level clear!", Detail(0), "Next level",
                    () => StartLevel(_levelIndex + 1), "Replay", Restart);
            else
                detail = ShowOverlay("All levels clear!", Detail(0), "Play again", () => StartLevel(0), "Replay", Restart);

            StartCoroutine(UiTween.CountUp(detail, Detail, moves, 0.5f));
        }

        private Text ShowOverlay(string title, string detail, string primary, Action onPrimary,
            string secondary, Action onSecondary)
        {
            CloseOverlay();

            Text detailText = BuildCard("Overlay", title, detail, primary, onPrimary, secondary, onSecondary,
                out Image shade, out Image card);
            _overlay = shade.gameObject;

            var fade = shade.gameObject.AddComponent<CanvasGroup>();
            StartCoroutine(UiTween.PopIn(card.rectTransform, fade, 0.22f));
            return detailText;
        }

        // The dimmed backdrop with its card, title, detail and buttons. No animation and no coroutines,
        // so the editor can build a sample of it too.
        private Text BuildCard(string name, string title, string detail, string primary, Action onPrimary,
            string secondary, Action onSecondary, out Image shade, out Image card)
        {
            shade = UiFactory.Box(name, _overlayRoot, new Color(0f, 0f, 0f, 0.65f));
            shade.raycastTarget = true; // blocks the board behind
            UiFactory.Stretch(shade.rectTransform);

            Sprite panelArt = Skin.Find("panel");
            card = UiFactory.Box("Card", shade.transform, Palette.Panel,
                panelArt != null ? panelArt : Sprites.Rounded);
            UiFactory.Place(card.rectTransform, Vector2.zero, new Vector2(620f, 520f));

            // Optional banner behind the title, only when the art exists.
            Sprite bannerArt = Skin.Find("banner");
            if (bannerArt != null)
            {
                Image banner = UiFactory.Box("Banner", card.transform, Palette.Frame, bannerArt);
                UiFactory.Place(banner.rectTransform, new Vector2(0f, 170f), new Vector2(600f, 110f));
            }

            Text titleText = UiFactory.Label("Title", card.transform, title, 60, Color.white);
            UiFactory.AddOutline(titleText);
            UiFactory.Place(titleText.rectTransform, new Vector2(0f, 170f), new Vector2(560f, 80f));

            Text detailText = UiFactory.Label("Detail", card.transform, detail, 36, Color.white);
            UiFactory.Place(detailText.rectTransform, new Vector2(0f, 50f), new Vector2(560f, 120f));

            UiFactory.Button("Primary", card.transform, primary, new Vector2(0f, -80f), new Vector2(360f, 90f),
                () => onPrimary?.Invoke());

            if (secondary != null)
            {
                UiFactory.Button("Secondary", card.transform, secondary, new Vector2(0f, -190f),
                    new Vector2(360f, 80f), () => onSecondary?.Invoke());
            }

            return detailText;
        }

        private void CloseOverlay()
        {
            if (_overlay == null) return;

            _overlay.SetActive(false);
            Destroy(_overlay);
            _overlay = null;
        }

        // ---------- Building ----------

        /// <summary>Builds the fixed screen objects (canvas, HUD, buttons, board root). Safe to call twice.</summary>
        public void BuildScreen()
        {
            if (_root != null) return;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("EventSystem", typeof(EventSystem));
                events.AddComponent<InputSystemUIInputModule>();
            }

            // One "UI" object, four canvases drawn back to front. Only the last three take clicks.
            var ui = new GameObject("UI");
            RectTransform backgroundRoot = BuildCanvas("BackgroundCanvas", ui.transform, 0, false);
            RectTransform boardRoot = BuildCanvas("BoardCanvas", ui.transform, 1, true);
            _root = BuildCanvas("HudCanvas", ui.transform, 2, true);
            _overlayRoot = BuildCanvas("OverlayCanvas", ui.transform, 3, true);

            Image background = UiFactory.Box("Background", backgroundRoot, Palette.Background);
            UiFactory.Stretch(background.rectTransform);

            _boardRect = UiFactory.Rect("Board", boardRoot);
            UiFactory.Place(_boardRect, new Vector2(0f, -30f), new Vector2(BoardArea, BoardArea));

            _levelText = UiFactory.Label("Level", _root, "", 40, Color.white);
            UiFactory.Place(_levelText.rectTransform, new Vector2(-330f, 580f), new Vector2(260f, 60f));

            _movesText = UiFactory.Label("Moves", _root, "", 40, Color.white);
            UiFactory.Place(_movesText.rectTransform, new Vector2(330f, 580f), new Vector2(260f, 60f));

            _timerText = UiFactory.Label("Timer", _root, "", 72, Color.white);
            UiFactory.Place(_timerText.rectTransform, new Vector2(0f, 570f), new Vector2(260f, 90f));

            _timerFill = UiFactory.Box("TimerFill", _root, Color.white);
            UiFactory.Place(_timerFill.rectTransform, new Vector2(0f, 510f), new Vector2(260f, 12f));

            _restartButton = UiFactory.Button("Restart", _root, "Restart", new Vector2(-330f, 500f), new Vector2(220f, 70f));
            _pauseButton = UiFactory.Button("Pause", _root, "Pause", new Vector2(330f, 500f), new Vector2(220f, 70f));

            _countdownText = UiFactory.Label("Countdown", _root, "", 220, Color.white);
            UiFactory.Place(_countdownText.rectTransform, new Vector2(0f, -30f), new Vector2(400f, 300f));
            _countdownText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(6f, -6f);
            _countdownText.gameObject.SetActive(false);

            _toastText = UiFactory.Label("Toast", _root, "", 40, Palette.Warning);
            UiFactory.Place(_toastText.rectTransform, new Vector2(0f, -530f), new Vector2(900f, 60f));

            ApplySkin(); // so the art shows in the editor, not only in Play mode
        }

        private static RectTransform BuildCanvas(string name, Transform parent, int order, bool interactive)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000f, 1300f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            if (interactive) go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        /// <summary>
        /// Editor only: fills the saved scene with a sample of what Play mode draws, namely the last level on the
        /// board, the HUD numbers and a hidden sample of the result card. Play mode clears and rebuilds all of it.
        /// </summary>
        public void BuildPreview(int levelIndex = -1)
        {
            if (_root == null || !LoadLevels()) return;

            _levelIndex = levelIndex >= 0 && levelIndex < _levels.Length ? levelIndex : _levels.Length - 1;
            _board = new Board(_levels[_levelIndex]);
            BuildBoard();

            _timeLeft = _levels[_levelIndex].time;
            _levelText.text = "Level " + (_levelIndex + 1) + "/" + _levels.Length;
            RefreshHud();

            for (int i = _overlayRoot.childCount - 1; i >= 0; i--)
                DestroyImmediate(_overlayRoot.GetChild(i).gameObject);

            BuildCard("ResultCardPreview", "Level clear!", "Moves: 18  (par 18)\nTime left: 42s", "Next level", null,
                "Replay", null, out Image shade, out Image _);
            shade.gameObject.SetActive(false); // tick it on in the Inspector to look at it
        }

        private RectTransform _doorsRoot;
        private RectTransform _blocksRoot;

        // An empty group centred on the board, so children keep the board's coordinates.
        private RectTransform BoardGroup(string name, Vector2 size)
        {
            RectTransform group = UiFactory.Rect(name, _boardRect);
            UiFactory.Place(group, Vector2.zero, size);
            return group;
        }

        private void BuildBoard()
        {
            for (int i = _boardRect.childCount - 1; i >= 0; i--)
            {
                GameObject child = _boardRect.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }

            _views.Clear();
            _doorViews.Clear();

            // Leave room for the doors on both sides.
            float cellsAcross = Mathf.Max(_board.Width, _board.Height) + DoorThickness * 2f + 0.4f;
            _cell = BoardArea / cellsAcross;
            float door = _cell * DoorThickness;
            var gridSize = new Vector2(_board.Width * _cell, _board.Height * _cell);

            Sprite frameArt = Skin.Find("frame");
            Image frame = UiFactory.Box("Frame", _boardRect, frameArt != null ? Color.white : Palette.Frame,
                frameArt != null ? frameArt : Sprites.Rounded);
            UiFactory.Place(frame.rectTransform, Vector2.zero, gridSize + Vector2.one * (door * 2f + 12f));

            Image floor = UiFactory.Box("Floor", _boardRect, Palette.Background);
            UiFactory.Place(floor.rectTransform, Vector2.zero, gridSize);

            // Groups keep the Hierarchy readable: Cells, Walls, Doors, then Blocks on top.
            RectTransform cellsRoot = BoardGroup("Cells", gridSize);
            RectTransform wallsRoot = BoardGroup("Walls", gridSize);
            _doorsRoot = BoardGroup("Doors", gridSize);

            Sprite cellArt = Skin.Find("cell");
            for (int y = 0; y < _board.Height; y++)
            {
                for (int x = 0; x < _board.Width; x++)
                {
                    Image cell = UiFactory.Box("Cell " + x + "," + y, cellsRoot, cellArt != null ? Color.white : Palette.Cell,
                        cellArt != null ? cellArt : Sprites.Rounded);
                    UiFactory.Place(cell.rectTransform, CellCentre(new GridPos(x, y)), Vector2.one * (_cell - 4f));
                }
            }

            Sprite wallArt = Skin.Find("wall");
            foreach (GridPos wall in _board.Walls)
            {
                Image block = UiFactory.Box("Wall", wallsRoot, wallArt != null ? Color.white : Palette.Wall, wallArt);
                UiFactory.Place(block.rectTransform, CellCentre(wall), Vector2.one * (_cell - 4f));
                if (wallArt != null) continue;

                Image mark = UiFactory.Box("Mark", block.transform, Palette.WallMark, Sprites.For(Symbol.Cross));
                UiFactory.Place(mark.rectTransform, Vector2.zero, Vector2.one * (_cell * 0.7f));
                mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }

            foreach (Door d in _board.Doors)
                BuildDoor(d, door);

            _originMark = UiFactory.Box("Origin", _boardRect, new Color(1f, 1f, 1f, 0.18f),
                Skin.Pick("origin", Sprites.Rounded));
            UiFactory.Place(_originMark.rectTransform, Vector2.zero, Vector2.one * (_cell - 8f));
            _originMark.gameObject.SetActive(false);

            _blocksRoot = BoardGroup("Blocks", gridSize);
            foreach (Block b in _board.Blocks)
                _views.Add(b.Id, BuildBlock(b));
        }

        // A block is drawn as a few rounded rectangles that may overlap (see MaximalRectangles), with one
        // outline round the whole shape. A bar or a square is a single rectangle. Studs are drawn once per
        // cell on top. Pointer events bubble up to the root.
        private BlockView BuildBlock(Block b)
        {
            const float gap = 4f; // blocks sit nearly shoulder to shoulder, like bricks

            Sprite art = Skin.Coloured("block", b.Color, out bool alreadyColoured);
            Sprite sprite = art != null ? art : Sprites.Rounded;
            Color color = art != null && alreadyColoured ? Color.white : Palette.ColorFor(b.Color);

            RectTransform root = UiFactory.Rect("Block " + b.Id, _blocksRoot);
            UiFactory.Place(root, Vector2.zero, new Vector2(b.Width * _cell, b.Height * _cell));

            // Two passes: first a dark, slightly larger copy of every rectangle (the edge), then the faces on top.
            // Because the edge is drawn for all rectangles before any face, the edge inside an overlap is covered
            // and only the outline of the whole shape is left.
            List<RectInt> pieces = MaximalRectangles(b);
            const float edgeWidth = 3f;
            Color edge = Color.Lerp(color, Color.black, 0.7f);
            foreach (RectInt piece in pieces)
            {
                Image outline = UiFactory.Box("Edge", root, edge, sprite);
                UiFactory.Place(outline.rectTransform, PieceCentre(b, piece),
                    new Vector2(piece.width * _cell - gap + edgeWidth * 2f, piece.height * _cell - gap + edgeWidth * 2f));
                outline.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0f, -7f);
            }

            // Tall rectangles first, wide ones last: the wide bar's flat bottom edge and lip then run unbroken
            // under the tall one. (The other order leaves a notch in the lip.)
            pieces.Sort((a, c) => (a.width - a.height).CompareTo(c.width - c.height));
            foreach (RectInt piece in pieces)
            {
                Image body = UiFactory.Box("Body", root, color, sprite);
                body.raycastTarget = true;
                UiFactory.Place(body.rectTransform, PieceCentre(b, piece),
                    new Vector2(piece.width * _cell - gap, piece.height * _cell - gap));
            }

            // The symbol goes on the cell closest to the middle of the block.
            GridPos middle = b.Cells[0];
            float closest = float.MaxValue;
            foreach (GridPos c in b.Cells)
            {
                float distance = LocalCentre(b, c).sqrMagnitude;
                if (distance < closest)
                {
                    closest = distance;
                    middle = c;
                }
            }

            // Studs: one set per cell, so bars and big blocks look like bricks without art for every shape.
            // The symbol's cell has none, so the two never sit on top of each other.
            Sprite studArt = Skin.Find("block_studs");
            Sprite studs = studArt != null ? studArt : Sprites.Studs;
            Color studColor = studArt != null ? Color.white : new Color(1f, 1f, 1f, 0.28f);
            foreach (GridPos c in b.Cells)
            {
                if (c == middle) continue;

                Image mark = UiFactory.Box("Studs", root, studColor, studs);
                UiFactory.Place(mark.rectTransform, LocalCentre(b, c), Vector2.one * (_cell - gap));
            }

            // Slightly see-through, so the white mark does not outshine the block.
            Image symbol = UiFactory.Box("Symbol", root, SymbolTint,
                Skin.Pick("symbol_" + b.Color, Sprites.For(Palette.SymbolFor(b.Color))));
            UiFactory.Place(symbol.rectTransform, LocalCentre(b, middle), Vector2.one * (_cell * 0.45f));

            var view = root.gameObject.AddComponent<BlockView>();
            view.Init(this, b.Id, BlockCentre(b, b.Position), _cell);
            return view;
        }

        // Every rectangle of cells that lies inside the block and cannot grow by a row or column. A bar or a
        // square gives one; an L gives two that overlap in its corner cell.
        private static List<RectInt> MaximalRectangles(Block b)
        {
            var cells = new HashSet<GridPos>(b.Cells);
            var result = new List<RectInt>();

            for (int y = 0; y < b.Height; y++)
            {
                for (int x = 0; x < b.Width; x++)
                {
                    for (int h = 1; y + h <= b.Height; h++)
                    {
                        for (int w = 1; x + w <= b.Width; w++)
                        {
                            var r = new RectInt(x, y, w, h);
                            if (!Filled(cells, r)) continue;

                            bool grows = Filled(cells, new RectInt(x - 1, y, w + 1, h))
                                || Filled(cells, new RectInt(x, y, w + 1, h))
                                || Filled(cells, new RectInt(x, y - 1, w, h + 1))
                                || Filled(cells, new RectInt(x, y, w, h + 1));
                            if (!grows) result.Add(r);
                        }
                    }
                }
            }

            return result;
        }

        private static bool Filled(HashSet<GridPos> cells, RectInt r)
        {
            for (int y = r.y; y < r.y + r.height; y++)
                for (int x = r.x; x < r.x + r.width; x++)
                    if (!cells.Contains(new GridPos(x, y))) return false;
            return true;
        }

        // Middle of a rectangle of cells, relative to the middle of the block's bounding box.
        private Vector2 PieceCentre(Block b, RectInt piece)
        {
            return new Vector2(
                (piece.x + (piece.width - 1) * 0.5f - (b.Width - 1) * 0.5f) * _cell,
                ((b.Height - 1) * 0.5f - (piece.y + (piece.height - 1) * 0.5f)) * _cell);
        }

        private void BuildDoor(Door door, float thickness)
        {
            float length = (door.To - door.From + 1) * _cell - 6f;
            float middle = (door.From + door.To) * 0.5f;
            float halfWidth = _board.Width * _cell * 0.5f;
            float halfHeight = _board.Height * _cell * 0.5f;
            float alongX = (middle - (_board.Width - 1) * 0.5f) * _cell;
            float alongY = ((_board.Height - 1) * 0.5f - middle) * _cell;

            Vector2 position;
            Vector2 size;
            switch (door.Side)
            {
                case Side.Top:
                    position = new Vector2(alongX, halfHeight + thickness * 0.5f);
                    size = new Vector2(length, thickness);
                    break;
                case Side.Bottom:
                    position = new Vector2(alongX, -halfHeight - thickness * 0.5f);
                    size = new Vector2(length, thickness);
                    break;
                case Side.Left:
                    position = new Vector2(-halfWidth - thickness * 0.5f, alongY);
                    size = new Vector2(thickness, length);
                    break;
                default:
                    position = new Vector2(halfWidth + thickness * 0.5f, alongY);
                    size = new Vector2(thickness, length);
                    break;
            }

            Sprite art = Skin.Coloured("door", door.Color, out bool alreadyColoured);
            Image image = UiFactory.Box("Door " + door.Color, _doorsRoot,
                art != null && alreadyColoured ? Color.white : Palette.ColorFor(door.Color), art);

            // Door art is drawn once, as a door on the top edge: long side horizontal, arrow pointing up.
            // It is turned for the other edges. The plain colour rectangle needs no turning.
            Quaternion turn = Quaternion.identity;
            if (art != null)
            {
                size = new Vector2(length, thickness);
                switch (door.Side)
                {
                    case Side.Bottom: turn = Quaternion.Euler(0f, 0f, 180f); break;
                    case Side.Left: turn = Quaternion.Euler(0f, 0f, 90f); break;
                    case Side.Right: turn = Quaternion.Euler(0f, 0f, -90f); break;
                }
            }

            UiFactory.Place(image.rectTransform, position, size);
            image.rectTransform.localRotation = turn;
            _doorViews.Add(new DoorView { Door = door, Image = image });

            Image symbol = UiFactory.Box("Symbol", image.transform, SymbolTint,
                Skin.Pick("symbol_" + door.Color, Sprites.For(Palette.SymbolFor(door.Color))));
            UiFactory.Place(symbol.rectTransform, Vector2.zero, Vector2.one * (thickness * 0.8f));
            symbol.rectTransform.localRotation = Quaternion.Inverse(turn); // the mark stays upright
        }
    }
}
