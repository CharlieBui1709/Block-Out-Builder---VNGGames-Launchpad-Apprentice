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

        // Fixed screen objects. They are built once in the editor (Tools > Block Out > Build Game Scene)
        // so they show up in the Hierarchy in Edit mode. The board itself is generated from levels.json.
        [SerializeField] private RectTransform _root;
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
            WireScreen();

            TextAsset asset = Resources.Load<TextAsset>("levels");
            LevelsFile file = asset != null ? JsonUtility.FromJson<LevelsFile>(asset.text) : null;
            if (file == null || file.levels == null || file.levels.Length == 0)
            {
                _state = State.Lost;
                _toastText.text = "levels.json is missing or empty";
                _toastLeft = float.MaxValue;
                return;
            }

            _levels = file.levels;
            StartLevel(0);
        }

        // Things a saved scene cannot keep: button listeners, generated sprites and the default input actions.
        private void WireScreen()
        {
            _restartButton.onClick.RemoveAllListeners();
            _restartButton.onClick.AddListener(Restart);
            _pauseButton.onClick.RemoveAllListeners();
            _pauseButton.onClick.AddListener(Pause);

            foreach (Button button in new[] { _restartButton, _pauseButton })
            {
                var image = (Image)button.targetGraphic;
                image.sprite = Sprites.Rounded;
                image.type = Image.Type.Sliced;
            }

            var module = FindAnyObjectByType<InputSystemUIInputModule>();
            if (module != null && module.actionsAsset == null) module.AssignDefaultActions();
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
                _countdownText.text = Mathf.Max(1, Mathf.CeilToInt(_countdown)).ToString();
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
            MoveResult result = _board.Drag(view.Id, _release);
            switch (result.Kind)
            {
                case MoveKind.Exited:
                    view.Exit(BlockCentre(block, result.To));
                    break;
                case MoveKind.Moved:
                    view.MoveTo(BlockCentre(block, result.To));
                    if (result.To != _wanted) Toast("Blocked");
                    break;
                case MoveKind.Blocked:
                    view.MoveTo(BlockCentre(block, result.From));
                    view.Shake();
                    Toast("Blocked");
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
            ShowOverlay("Time's up", "The timer ran out.", "Retry", Restart, null, null);
        }

        private void ShowWin()
        {
            string detail = "Moves: " + _board.MovesCount + "\nTime left: " + Mathf.CeilToInt(_timeLeft) + "s";
            if (_levelIndex + 1 < _levels.Length)
                ShowOverlay("Level clear!", detail, "Next level", () => StartLevel(_levelIndex + 1), "Replay", Restart);
            else
                ShowOverlay("All levels clear!", detail, "Play again", () => StartLevel(0), "Replay", Restart);
        }

        private void ShowOverlay(string title, string detail, string primary, Action onPrimary,
            string secondary, Action onSecondary)
        {
            CloseOverlay();

            Image shade = UiFactory.Box("Overlay", _root, new Color(0f, 0f, 0f, 0.65f));
            shade.raycastTarget = true; // blocks the board behind
            UiFactory.Stretch(shade.rectTransform);
            _overlay = shade.gameObject;

            Image card = UiFactory.Box("Card", shade.transform, Palette.Panel, Sprites.Rounded);
            UiFactory.Place(card.rectTransform, Vector2.zero, new Vector2(620f, 520f));

            Text titleText = UiFactory.Label("Title", card.transform, title, 60, Color.white);
            UiFactory.Place(titleText.rectTransform, new Vector2(0f, 170f), new Vector2(560f, 80f));

            Text detailText = UiFactory.Label("Detail", card.transform, detail, 36, Color.white);
            UiFactory.Place(detailText.rectTransform, new Vector2(0f, 50f), new Vector2(560f, 120f));

            UiFactory.Button("Primary", card.transform, primary, new Vector2(0f, -80f), new Vector2(360f, 90f),
                () => onPrimary());

            if (secondary != null)
            {
                UiFactory.Button("Secondary", card.transform, secondary, new Vector2(0f, -190f),
                    new Vector2(360f, 80f), () => onSecondary());
            }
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

            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000f, 1300f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            _root = (RectTransform)canvasObject.transform;

            Image background = UiFactory.Box("Background", _root, Palette.Background);
            UiFactory.Stretch(background.rectTransform);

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

            _boardRect = UiFactory.Rect("Board", _root);
            UiFactory.Place(_boardRect, new Vector2(0f, -30f), new Vector2(BoardArea, BoardArea));

            _countdownText = UiFactory.Label("Countdown", _root, "", 220, Color.white);
            UiFactory.Place(_countdownText.rectTransform, new Vector2(0f, -30f), new Vector2(400f, 300f));
            _countdownText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(6f, -6f);
            _countdownText.gameObject.SetActive(false);

            _toastText = UiFactory.Label("Toast", _root, "", 40, Palette.Warning);
            UiFactory.Place(_toastText.rectTransform, new Vector2(0f, -530f), new Vector2(900f, 60f));
        }

        private void BuildBoard()
        {
            for (int i = _boardRect.childCount - 1; i >= 0; i--)
            {
                GameObject child = _boardRect.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            _views.Clear();

            // Leave room for the doors on both sides.
            float cellsAcross = Mathf.Max(_board.Width, _board.Height) + DoorThickness * 2f + 0.4f;
            _cell = BoardArea / cellsAcross;
            float door = _cell * DoorThickness;
            var gridSize = new Vector2(_board.Width * _cell, _board.Height * _cell);

            Image frame = UiFactory.Box("Frame", _boardRect, Palette.Frame, Sprites.Rounded);
            UiFactory.Place(frame.rectTransform, Vector2.zero, gridSize + Vector2.one * (door * 2f + 12f));

            Image floor = UiFactory.Box("Floor", _boardRect, Palette.Background);
            UiFactory.Place(floor.rectTransform, Vector2.zero, gridSize);

            Sprite cellArt = Skin.Find("cell");
            for (int y = 0; y < _board.Height; y++)
            {
                for (int x = 0; x < _board.Width; x++)
                {
                    Image cell = UiFactory.Box("Cell", _boardRect, cellArt != null ? Color.white : Palette.Cell,
                        cellArt != null ? cellArt : Sprites.Rounded);
                    UiFactory.Place(cell.rectTransform, CellCentre(new GridPos(x, y)), Vector2.one * (_cell - 4f));
                }
            }

            Sprite wallArt = Skin.Find("wall");
            foreach (GridPos wall in _board.Walls)
            {
                Image block = UiFactory.Box("Wall", _boardRect, wallArt != null ? Color.white : Palette.Wall, wallArt);
                UiFactory.Place(block.rectTransform, CellCentre(wall), Vector2.one * (_cell - 4f));
                if (wallArt != null) continue;

                Image mark = UiFactory.Box("Mark", block.transform, Palette.WallMark, Sprites.For(Symbol.Cross));
                UiFactory.Place(mark.rectTransform, Vector2.zero, Vector2.one * (_cell * 0.7f));
                mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }

            foreach (Door d in _board.Doors)
                BuildDoor(d, door);

            _originMark = UiFactory.Box("Origin", _boardRect, new Color(1f, 1f, 1f, 0.18f), Sprites.Rounded);
            UiFactory.Place(_originMark.rectTransform, Vector2.zero, Vector2.one * (_cell - 8f));
            _originMark.gameObject.SetActive(false);

            foreach (Block b in _board.Blocks)
                _views.Add(b.Id, BuildBlock(b));
        }

        // A block is one rounded rectangle when its cells fill their bounding box, and one rounded square
        // per cell (joined by small bridges) for other shapes. The pointer events bubble up to the root.
        private BlockView BuildBlock(Block b)
        {
            const float gap = 10f;

            Sprite art = Skin.Coloured("block", b.Color, out bool alreadyColoured);
            Sprite sprite = art != null ? art : Sprites.Rounded;
            Color color = art != null && alreadyColoured ? Color.white : Palette.ColorFor(b.Color);

            RectTransform root = UiFactory.Rect("Block " + b.Id, _boardRect);
            UiFactory.Place(root, Vector2.zero, new Vector2(b.Width * _cell, b.Height * _cell));

            if (b.IsRectangle)
            {
                Image body = UiFactory.Box("Body", root, color, sprite);
                body.raycastTarget = true;
                UiFactory.Place(body.rectTransform, Vector2.zero,
                    new Vector2(b.Width * _cell - gap, b.Height * _cell - gap));
                body.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0f, -7f);
            }
            else
            {
                var occupied = new HashSet<GridPos>(b.Cells);
                foreach (GridPos c in b.Cells)
                {
                    Image part = UiFactory.Box("Part", root, color, sprite);
                    part.raycastTarget = true;
                    UiFactory.Place(part.rectTransform, LocalCentre(b, c), Vector2.one * (_cell - gap));

                    foreach (GridPos next in new[] { new GridPos(c.X + 1, c.Y), new GridPos(c.X, c.Y + 1) })
                    {
                        if (!occupied.Contains(next)) continue;

                        bool horizontal = next.X != c.X;
                        Image bridge = UiFactory.Box("Bridge", root, color);
                        bridge.raycastTarget = true;
                        // A little narrower than the squares so it does not poke out at their rounded corners.
                        float neck = _cell - gap - 28f;
                        UiFactory.Place(bridge.rectTransform, (LocalCentre(b, c) + LocalCentre(b, next)) * 0.5f,
                            horizontal ? new Vector2(gap + 4f, neck) : new Vector2(neck, gap + 4f));
                    }
                }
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

            Image symbol = UiFactory.Box("Symbol", root, Color.white,
                Skin.Pick("symbol_" + b.Color, Sprites.For(Palette.SymbolFor(b.Color))));
            UiFactory.Place(symbol.rectTransform, LocalCentre(b, middle), Vector2.one * (_cell * 0.45f));

            var view = root.gameObject.AddComponent<BlockView>();
            view.Init(this, b.Id, BlockCentre(b, b.Position), _cell);
            return view;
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
            Image image = UiFactory.Box("Door " + door.Color, _boardRect,
                art != null && alreadyColoured ? Color.white : Palette.ColorFor(door.Color), art);
            UiFactory.Place(image.rectTransform, position, size);

            Image symbol = UiFactory.Box("Symbol", image.transform, Color.white,
                Skin.Pick("symbol_" + door.Color, Sprites.For(Palette.SymbolFor(door.Color))));
            UiFactory.Place(symbol.rectTransform, Vector2.zero, Vector2.one * (thickness * 0.8f));
        }
    }
}
