using System;
using System.Collections;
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
        private const float BoardY = -85f; // the board sits a little lower to leave room for the HUD
        private const float DoorThickness = 0.6f; // in cells: the width of the board's rim, which the doors fill edge to edge
        private const float FrameArtBorder = 40f;  // the frame sprite's rim at the top and sides, in canvas pixels
        private const float FrameArtLip = 47f;     // and at the bottom, where the dark lip is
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
        [SerializeField] private Image _background;

        // HUD art found by ApplySkin. The timer plate and the bar change picture as time runs out.
        private Image _timerPlate;
        private Image _timerIcon;
        private Image _toastPlate;
        private Text _parText;
        private Sprite _iconTimer, _iconAlert;
        private Sprite _plateNormal, _plateCaution, _plateDanger;
        private Sprite _barGreen, _barYellow, _barRed;

        private const float BarWidth = 240f;
        private const float BarHeight = 20f;
        private const float BarY = 515f;

        private enum CardKind { Win, Lose, Info }

        // Looks that can be switched on again. Not const, so the code behind them still compiles without warnings.
        private static readonly bool ShowStuds = false;       // the round bumps on every cell of a block
        private static readonly bool ShowDoorSymbols = false; // the colour-blind mark on each door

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
            if (_background != null)
            {
                Sprite sky = Skin.Find("background");
                if (sky != null)
                {
                    _background.sprite = sky;
                    _background.type = Image.Type.Simple;
                    _background.color = Color.white;
                }
            }

            // Restart is a green button and pause a blue one, each with a white icon and a word beneath.
            UiFactory.SkinButton(_restartButton, "green");
            UiFactory.SkinButton(_pauseButton, "blue");
            UiFactory.StyleButton(_restartButton);
            UiFactory.StyleButton(_pauseButton);
            UiFactory.Place((RectTransform)_restartButton.transform, new Vector2(-110f, 432f), Vector2.one * 104f);
            UiFactory.Place((RectTransform)_pauseButton.transform, new Vector2(110f, 432f), Vector2.one * 104f);
            ApplyIcon(_restartButton, "icon_restart");
            ApplyIcon(_pauseButton, "icon_pause");
            HudWord("RestartWord", "Restart", new Vector2(-110f, 360f));
            HudWord("PauseWord", "Pause", new Vector2(110f, 360f));

            // The three chips: Level on the left, Moves and Par stacked on the right.
            if (_parText == null)
            {
                Transform found = _root.Find("Par");
                _parText = found != null ? found.GetComponent<Text>() : UiFactory.Label("Par", _root, "", 30, Color.white);
            }

            PlaceText(_levelText, new Vector2(-345f, 562f), new Vector2(210f, 66f), 32);
            PlaceText(_movesText, new Vector2(345f, 586f), new Vector2(210f, 58f), 30);
            PlaceText(_parText, new Vector2(345f, 522f), new Vector2(210f, 58f), 30);

            UiFactory.AddOutline(_levelText);
            UiFactory.AddOutline(_movesText);
            UiFactory.AddOutline(_parText);
            UiFactory.AddOutline(_timerText);

            // The countdown number sits straight on the sky, so it gets a thick dark edge.
            var edge = _countdownText.GetComponent<Outline>();
            if (edge == null) edge = _countdownText.gameObject.AddComponent<Outline>();
            edge.effectColor = Palette.Ink;
            edge.effectDistance = new Vector2(6f, -6f);

            ApplyHudPlates();
        }

        // The plates and bars behind the HUD text. Each one is optional: without its art the text stays bare.
        // They are created once, in order, behind the texts, and found again by name on later runs.
        private void ApplyHudPlates()
        {
            _plateNormal = Skin.Find("timer_normal");
            _plateCaution = Skin.Find("timer_caution");
            _plateDanger = Skin.Find("timer_danger");
            _barGreen = Skin.Find("progress_green");
            _barYellow = Skin.Find("progress_yellow");
            _barRed = Skin.Find("progress_red");

            _iconTimer = Skin.Find("icon_timer");
            _iconAlert = Skin.Find("icon_alert");

            int order = 0;
            Plate("LevelChip", _plateNormal, _levelText.rectTransform.anchoredPosition, _levelText.rectTransform.sizeDelta, ref order);
            Plate("MovesChip", _plateNormal, _movesText.rectTransform.anchoredPosition, _movesText.rectTransform.sizeDelta, ref order);
            Plate("ParChip", _plateNormal, _parText.rectTransform.anchoredPosition, _parText.rectTransform.sizeDelta, ref order);

            // The timer: one plate with a stopwatch on the left, the seconds beside it and the bar along the bottom.
            var timerAt = new Vector2(0f, 550f);
            _timerPlate = Plate("TimerPill", _plateNormal, timerAt, new Vector2(340f, 120f), ref order);
            _timerIcon = Plate("TimerIcon", _iconTimer, timerAt + new Vector2(-108f, 16f), new Vector2(60f, 60f), ref order);
            if (_timerPlate != null)
            {
                PlaceText(_timerText, timerAt + new Vector2(30f, 18f), new Vector2(190f, 76f), 64);
                _timerText.color = Color.white;
            }

            // The bar inside the plate: a track with a fill that shrinks from the right.
            Plate("TimerTrack", Skin.Find("progress_track"), new Vector2(0f, BarY), new Vector2(BarWidth + 10f, BarHeight + 10f), ref order);
            _timerFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _timerFill.rectTransform.anchoredPosition = new Vector2(-BarWidth * 0.5f, BarY);
            if (_barGreen != null) _timerFill.type = Image.Type.Sliced;

            // The message line: white plate, dark text.
            _toastPlate = Plate("ToastPill", Skin.Find("message_pill"), _toastText.rectTransform.anchoredPosition, new Vector2(720f, 84f), ref order);
            if (_toastPlate != null)
            {
                _toastText.color = Palette.Ink;
                _toastPlate.gameObject.SetActive(!string.IsNullOrEmpty(_toastText.text));
            }
        }

        private static void PlaceText(Text text, Vector2 position, Vector2 size, int fontSize)
        {
            UiFactory.Place(text.rectTransform, position, size);
            text.fontSize = fontSize;
        }

        // The word under a round-ish button. Made once, found again by name later.
        private void HudWord(string name, string content, Vector2 position)
        {
            Transform existing = _root.Find(name);
            Text word = existing != null ? existing.GetComponent<Text>() : UiFactory.Label(name, _root, content, 28, Palette.Ink);
            word.color = Palette.Ink;
            UiFactory.Place(word.rectTransform, position, new Vector2(200f, 36f));
        }

        private Image Plate(string name, Sprite art, Vector2 position, Vector2 size, ref int order)
        {
            if (art == null) return null;

            Transform existing = _root.Find(name);
            Image image = existing != null ? existing.GetComponent<Image>() : UiFactory.Box(name, _root, Color.white, art);
            image.sprite = art;
            image.type = art.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Color.white;
            UiFactory.Place(image.rectTransform, position, size);
            image.transform.SetSiblingIndex(order++);
            return image;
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

            if (_toastPlate != null) _toastPlate.gameObject.SetActive(!string.IsNullOrEmpty(_toastText.text));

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

            _timerText.text = seconds.ToString("00"); // seconds only, as in the mockup: 72, 21, 07

            // The stopwatch turns into a warning sign in the last tenth of the time.
            if (_timerIcon != null)
            {
                Sprite icon = ratio < 0.1f && _iconAlert != null ? _iconAlert : _iconTimer;
                if (icon != null) _timerIcon.sprite = icon;
            }

            int par = _levels[_levelIndex].par;
            if (_parText != null) _parText.text = par > 0 ? "Par " + par : "";

            // With the art, urgency shows in the picture: a yellow ring round the plate and a yellow bar below 30%,
            // a red plate and a red bar below 10%. The text stays white on the dark plate. Without it, the text and bar change colour.
            Sprite plate = ratio < 0.1f ? _plateDanger : ratio < 0.3f ? _plateCaution : _plateNormal;
            if (_timerPlate != null && plate != null)
            {
                _timerPlate.sprite = plate;
                _timerText.color = Color.white;
            }
            else
            {
                _timerText.color = color;
            }

            Sprite bar = ratio < 0.1f ? _barRed : ratio < 0.3f ? _barYellow : _barGreen;
            if (bar != null)
            {
                _timerFill.sprite = bar;
                _timerFill.color = Color.white;
            }
            else
            {
                _timerFill.color = color;
            }

            // A sliced bar cannot be narrower than its two corners, so the fill keeps a small minimum until time is up.
            float fillWidth = ratio <= 0f ? 0f : Mathf.Max(BarHeight, BarWidth * ratio);
            _timerFill.rectTransform.sizeDelta = new Vector2(fillWidth, BarHeight);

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
            ShowOverlay(CardKind.Info, -1, "Paused", new CardRow[0], -1f, "Resume", () =>
            {
                CloseOverlay();
                _state = State.Playing;
            }, "Restart", Restart);
        }

        private void Lose()
        {
            CancelDrag();
            _state = State.Lost;
            int total = _board.Blocks.Count;
            int exited = _board.ExitedCount;

            // The card says how far you got: "7 / 10 blocks out" with a bar under it.
            ShowOverlay(CardKind.Lose, -1, "Time's up", new[] { new CardRow("", exited + " / " + total + " blocks out") },
                total > 0 ? (float)exited / total : 0f, "Retry", Restart, null, null);
        }

        private void ShowWin()
        {
            LevelData level = _levels[_levelIndex];
            int moves = _board.MovesCount;
            int timeLeft = Mathf.CeilToInt(_timeLeft);
            bool perfect = level.par > 0 && moves <= level.par;

            // The move count climbs up from 0 when the card appears.
            string MovesText(int shownMoves) => shownMoves + (level.par > 0 ? " (par " + level.par + ")" : "");
            var rows = new[] { new CardRow("Moves", MovesText(0)), new CardRow("Time left", timeLeft + "s") };

            // Three stars for matching the par, two for up to three moves over it, one for finishing at all.
            int earned = level.par <= 0 || moves <= level.par ? 3 : moves <= level.par + 3 ? 2 : 1;

            Text movesValue;
            if (_levelIndex + 1 < _levels.Length)
                movesValue = ShowOverlay(CardKind.Win, earned, perfect ? "Perfect!" : "Level clear!", rows, -1f, "Next level",
                    () => StartLevel(_levelIndex + 1), "Replay", Restart);
            else
                movesValue = ShowOverlay(CardKind.Win, earned, "All levels clear!", rows, -1f, "Play again", () => StartLevel(0), "Replay", Restart);

            StartCoroutine(UiTween.CountUp(movesValue, MovesText, moves, 0.5f));

            // The card was built with the earned stars already lit. Put them out, then light them one by one.
            Transform card = movesValue.transform.parent.parent;
            var stars = new List<Image>();
            for (int i = 0; i < 3; i++)
            {
                Transform star = card.Find("Star" + i);
                if (star != null) stars.Add(star.GetComponent<Image>());
            }

            if (stars.Count > 0) StartCoroutine(RevealStars(stars, earned));
        }

        private IEnumerator RevealStars(List<Image> stars, int earned)
        {
            Sprite lit = Skin.Find("star_filled");
            Sprite dark = Skin.Find("star_empty");
            foreach (Image star in stars) star.sprite = dark;

            yield return new WaitForSeconds(0.45f); // let the card pop in first
            for (int i = 0; i < earned && i < stars.Count; i++)
            {
                if (stars[i] == null) yield break; // the card was closed meanwhile
                stars[i].sprite = lit;
                StartCoroutine(UiTween.Pulse(stars[i].rectTransform, 1.4f, 0.28f));
                yield return new WaitForSeconds(0.2f);
            }
        }

        // One line of a card: a label on the left and a value on the right ("Moves  7 (par 7)").
        private readonly struct CardRow
        {
            public readonly string Label;
            public readonly string Value;

            public CardRow(string label, string value)
            {
                Label = label;
                Value = value;
            }
        }

        // Returns the value text of the first row (the win card counts its moves up in it), or null without rows.
        private Text ShowOverlay(CardKind kind, int stars, string title, CardRow[] rows, float progress, string primary,
            Action onPrimary, string secondary, Action onSecondary)
        {
            CloseOverlay();

            Text firstValue = BuildCard("Overlay", kind, stars, title, rows, progress, primary, onPrimary, secondary, onSecondary,
                out Image shade, out Image card);
            _overlay = shade.gameObject;

            var fade = shade.gameObject.AddComponent<CanvasGroup>();
            StartCoroutine(UiTween.PopIn(card.rectTransform, fade, 0.22f));
            return firstValue;
        }

        // The dimmed backdrop with its card: banner, rows, stars, a progress bar and buttons. No animation and no
        // coroutines, so the editor can build a sample of it too.
        // stars is how many of the three stars are lit, or -1 for a card with none (pause and loss).
        // progress is 0..1 for a bar under the rows, or -1 for no bar.
        private Text BuildCard(string name, CardKind kind, int stars, string title, CardRow[] rows, float progress,
            string primary, Action onPrimary, string secondary, Action onSecondary, out Image shade, out Image card)
        {
            // Layout, from the top of the card. The card is as tall as its contents need. y grows upwards.
            Sprite starLit = Skin.Find("star_filled");
            Sprite starDark = Skin.Find("star_empty");
            bool withStars = stars >= 0 && starLit != null && starDark != null;
            bool withBar = progress >= 0f;
            float height, titleY, rowY, starsY = 0f, barY = 0f, primaryY, secondaryY;
            if (withStars)
            {
                height = 620f; titleY = 250f; rowY = 158f; starsY = -8f; primaryY = -120f; secondaryY = -222f;
            }
            else if (withBar)
            {
                height = 410f; titleY = 140f; rowY = 40f; barY = -30f; primaryY = -115f; secondaryY = -215f;
            }
            else if (rows.Length > 0)
            {
                height = 520f; titleY = 170f; rowY = 75f; primaryY = -100f; secondaryY = -200f;
            }
            else
            {
                height = 350f; titleY = 110f; rowY = 0f; primaryY = -10f; secondaryY = -110f;
            }

            // The shade is the dimmer art (it carries its own see-through), or plain black at 65% without it.
            Sprite dimmer = Skin.Find("overlay_dimmer");
            shade = UiFactory.Box(name, _overlayRoot, dimmer != null ? Color.white : new Color(0f, 0f, 0f, 0.65f), dimmer);
            shade.type = Image.Type.Simple;
            shade.raycastTarget = true; // blocks the board behind
            UiFactory.Stretch(shade.rectTransform);

            // A white card with dark text. Without the white card art, the old dark card with white text.
            Sprite panelArt = Skin.Find("panel_white");
            card = UiFactory.Box("Card", shade.transform, panelArt != null ? Color.white : Palette.Panel,
                panelArt != null ? panelArt : Sprites.Rounded);
            UiFactory.Place(card.rectTransform, Vector2.zero, new Vector2(620f, height));
            Color bodyText = panelArt != null ? Palette.Ink : Color.white;

            // The banner behind the title says what happened: gold for a win, coral for a loss, blue for a pause.
            string bannerName = kind == CardKind.Win ? "banner_gold" : kind == CardKind.Lose ? "banner_coral" : "banner";
            Color bannerTint = kind == CardKind.Win ? Palette.Gold : kind == CardKind.Lose ? Palette.Coral : Palette.Info;
            Sprite bannerArt = Skin.Find(bannerName);
            bool bannerHasColour = bannerArt != null && kind != CardKind.Info;
            if (bannerArt == null) bannerArt = Skin.Find("banner");
            if (bannerArt != null)
            {
                Image banner = UiFactory.Box("Banner", card.transform, bannerHasColour ? Color.white : bannerTint, bannerArt);
                UiFactory.Place(banner.rectTransform, new Vector2(0f, titleY), new Vector2(600f, 110f));
            }

            // The star row under the banner: lit stars first, so a sample built in the editor shows the result.
            if (withStars)
            {
                for (int i = 0; i < 3; i++)
                {
                    Image star = UiFactory.Box("Star" + i, card.transform, Color.white, i < stars ? starLit : starDark);
                    star.type = Image.Type.Simple;
                    UiFactory.Place(star.rectTransform, new Vector2((i - 1) * 118f, starsY), Vector2.one * 96f);
                }
            }

            // Dark text on the gold banner, white on the coral and blue ones.
            Color titleColor = bannerArt != null && kind == CardKind.Win ? Palette.Ink : Color.white;
            Text titleText = UiFactory.Label("Title", card.transform, title, 60, titleColor);
            if (titleColor == Color.white) UiFactory.AddOutline(titleText);
            UiFactory.Place(titleText.rectTransform, new Vector2(0f, titleY), new Vector2(560f, 80f));

            // The rows, one under the other. The first row's value is returned so the caller can animate it.
            Text firstValue = null;
            for (int i = 0; i < rows.Length; i++)
            {
                Text value = BuildRow(card.transform, rows[i], rowY - i * 72f, bodyText);
                if (firstValue == null) firstValue = value;
            }

            if (withBar) BuildProgress(card.transform, barY, progress);

            // The main action is green and the second one blue.
            UiFactory.Button("Primary", card.transform, primary, new Vector2(0f, primaryY), new Vector2(360f, 90f),
                () => onPrimary?.Invoke(), "green");

            if (secondary != null)
            {
                UiFactory.Button("Secondary", card.transform, secondary, new Vector2(0f, secondaryY),
                    new Vector2(360f, 80f), () => onSecondary?.Invoke(), "blue");
            }

            return firstValue;
        }

        // A white rounded row with the label at its left edge and the value at its right edge.
        // A row with no label centres its value.
        private static Text BuildRow(Transform parent, CardRow row, float y, Color ink)
        {
            Sprite art = Skin.Find("message_pill");
            Image plate = UiFactory.Box("Row", parent, art != null ? Color.white : new Color(0.93f, 0.95f, 0.99f),
                art != null ? art : Sprites.Rounded);
            UiFactory.Place(plate.rectTransform, new Vector2(0f, y), new Vector2(540f, 64f));

            bool hasLabel = !string.IsNullOrEmpty(row.Label);
            if (hasLabel)
            {
                Text label = UiFactory.Label("Label", plate.transform, row.Label, 32, ink);
                label.alignment = TextAnchor.MiddleLeft;
                UiFactory.Stretch(label.rectTransform);
                label.rectTransform.offsetMin = new Vector2(30f, 0f);
                label.rectTransform.offsetMax = new Vector2(-30f, 0f);
            }

            Text value = UiFactory.Label("Value", plate.transform, row.Value, 32, ink);
            value.alignment = hasLabel ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            UiFactory.Stretch(value.rectTransform);
            value.rectTransform.offsetMin = new Vector2(30f, 0f);
            value.rectTransform.offsetMax = new Vector2(-30f, 0f);
            return value;
        }

        // A green fill on a grey track. The fill keeps its two rounded ends, so it is never narrower than the bar is tall.
        private static void BuildProgress(Transform parent, float y, float ratio)
        {
            Sprite track = Skin.Find("progress_track");
            Sprite fill = Skin.Find("progress_green");
            if (track == null || fill == null) return;

            const float width = 520f;
            const float height = 28f;
            Image back = UiFactory.Box("ProgressTrack", parent, Color.white, track);
            UiFactory.Place(back.rectTransform, new Vector2(0f, y), new Vector2(width + 10f, height + 10f));

            if (ratio <= 0f) return;

            Image bar = UiFactory.Box("ProgressFill", parent, Color.white, fill);
            RectTransform rect = bar.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(-width * 0.5f, y);
            rect.sizeDelta = new Vector2(Mathf.Max(height, width * Mathf.Clamp01(ratio)), height);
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

            _background = UiFactory.Box("Background", backgroundRoot, Palette.Background); // the sky art replaces the colour
            UiFactory.Stretch(_background.rectTransform);

            _boardRect = UiFactory.Rect("Board", boardRoot);
            UiFactory.Place(_boardRect, new Vector2(0f, BoardY), new Vector2(BoardArea, BoardArea));

            _levelText = UiFactory.Label("Level", _root, "", 40, Color.white);
            UiFactory.Place(_levelText.rectTransform, new Vector2(-330f, 580f), new Vector2(260f, 60f));

            _movesText = UiFactory.Label("Moves", _root, "", 40, Color.white);
            UiFactory.Place(_movesText.rectTransform, new Vector2(330f, 580f), new Vector2(260f, 60f));

            _timerText = UiFactory.Label("Timer", _root, "", 72, Color.white);
            UiFactory.Place(_timerText.rectTransform, new Vector2(0f, 570f), new Vector2(260f, 90f));

            _timerFill = UiFactory.Box("TimerFill", _root, Color.white);
            UiFactory.Place(_timerFill.rectTransform, new Vector2(0f, BarY), new Vector2(BarWidth, BarHeight));

            _restartButton = UiFactory.Button("Restart", _root, "Restart", new Vector2(-330f, 500f), new Vector2(220f, 70f));
            _pauseButton = UiFactory.Button("Pause", _root, "Pause", new Vector2(330f, 500f), new Vector2(220f, 70f));

            _countdownText = UiFactory.Label("Countdown", _root, "", 220, Color.white);
            UiFactory.Place(_countdownText.rectTransform, new Vector2(0f, BoardY), new Vector2(400f, 300f));
            _countdownText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(6f, -6f);
            _countdownText.gameObject.SetActive(false);

            _toastText = UiFactory.Label("Toast", _root, "", 40, Palette.Warning);
            UiFactory.Place(_toastText.rectTransform, new Vector2(0f, BoardY - 490f), new Vector2(900f, 60f));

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

            // The three cards, switched off. Tick one on in the Inspector to look at it.
            BuildCard("WinCardPreview", CardKind.Win, 2, "Level clear!",
                new[] { new CardRow("Moves", "20 (par 18)"), new CardRow("Time left", "42s") }, -1f, "Next level", null,
                "Replay", null, out Image win, out Image _);
            BuildCard("LoseCardPreview", CardKind.Lose, -1, "Time's up", new[] { new CardRow("", "7 / 10 blocks out") }, 0.7f,
                "Retry", null, null, null, out Image lose, out Image _);
            BuildCard("PauseCardPreview", CardKind.Info, -1, "Paused", new CardRow[0], -1f, "Resume", null,
                "Restart", null, out Image pause, out Image _);
            win.gameObject.SetActive(false);
            lose.gameObject.SetActive(false);
            pause.gameObject.SetActive(false);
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
            float cellsAcross = Mathf.Max(_board.Width, _board.Height) + DoorThickness * 2f + 0.1f;
            _cell = BoardArea / cellsAcross;
            float door = _cell * DoorThickness;
            var gridSize = new Vector2(_board.Width * _cell, _board.Height * _cell);

            Sprite frameArt = Skin.Find("frame");
            Image frame = UiFactory.Box("Frame", _boardRect, frameArt != null ? Color.white : Palette.Frame,
                frameArt != null ? frameArt : Sprites.Rounded);
            // The frame is the grid plus a rim as wide as the doors are thick, so it hugs the cells. The sprite's
            // border is only as wide as its decoration, and the multiplier stretches that decoration to the width of a
            // door, so the rings run right up to the cells. The bottom rim carries the dark lip, so it is a little deeper.
            float lip = frameArt != null ? door * (FrameArtLip / FrameArtBorder - 1f) : 0f;
            UiFactory.Place(frame.rectTransform, new Vector2(0f, -lip * 0.5f), gridSize + new Vector2(door * 2f, door * 2f + lip));
            if (frameArt != null) frame.pixelsPerUnitMultiplier = FrameArtBorder / door;

            Image floor = UiFactory.Box("Floor", _boardRect, Palette.Floor);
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
            // They are off by default (ShowStuds), which leaves each block a clean, flat colour.
            if (ShowStuds)
            {
                Sprite studArt = Skin.Find("block_studs");
                Sprite studs = studArt != null ? studArt : Sprites.Studs;
                Color studColor = studArt != null ? Color.white : new Color(1f, 1f, 1f, 0.28f);
                foreach (GridPos c in b.Cells)
                {
                    if (c == middle) continue;

                    Image mark = UiFactory.Box("Studs", root, studColor, studs);
                    UiFactory.Place(mark.rectTransform, LocalCentre(b, c), Vector2.one * (_cell - gap));
                }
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
            float length = (door.To - door.From + 1) * _cell - 2f; // the full span of its cells, a hair short so neighbours do not touch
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

            // A door is just the coloured bar: no arrow and, by default, no mark. The colour says which block fits.
            // Switch ShowDoorSymbols on to put the colour-blind mark back in the middle of each door.
            if (!ShowDoorSymbols) return;

            Image symbol = UiFactory.Box("Symbol", image.transform, SymbolTint,
                Skin.Pick("symbol_" + door.Color, Sprites.For(Palette.SymbolFor(door.Color))));
            UiFactory.Place(symbol.rectTransform, Vector2.zero, Vector2.one * (thickness * 0.55f));
            symbol.rectTransform.localRotation = Quaternion.Inverse(turn); // the mark stays upright
        }
    }
}
