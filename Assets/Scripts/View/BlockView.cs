using UnityEngine;
using UnityEngine.EventSystems;

namespace BlockOut.View
{
    /// <summary>
    /// One block on screen: forwards pointer events to the controller and animates itself
    /// (sliding cell to cell, lifting while held, shaking when blocked, leaving through a door).
    /// </summary>
    public sealed class BlockView : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float SecondsPerCell = 0.09f;
        private const float ExitSeconds = 0.22f;
        private const float ShakeSeconds = 0.25f;
        private const float SquashSeconds = 0.12f;

        private GameController _game;
        private RectTransform _rect;
        private CanvasGroup _group;
        private float _cell;
        private Vector2 _current;
        private Vector2 _target;
        private float _shake;
        private float _exit = -1f;
        private bool _lifted;
        private float _lift = 1f;
        private float _squash;
        private bool _moving;
        private Vector2 _heading;

        public string Id { get; private set; }

        public void Init(GameController game, string id, Vector2 position, float cell)
        {
            _game = game;
            Id = id;
            _cell = cell;
            _rect = (RectTransform)transform;
            _group = gameObject.AddComponent<CanvasGroup>();
            _current = _target = position;
            _rect.anchoredPosition = position;
        }

        public void MoveTo(Vector2 position) => _target = position;

        public void SetLifted(bool lifted)
        {
            _lifted = lifted;
            if (lifted) transform.SetAsLastSibling();
        }

        public void Shake() => _shake = ShakeSeconds;

        public void Exit(Vector2 doorPosition)
        {
            _target = doorPosition;
            _exit = 0f;
            _group.blocksRaycasts = false;
        }

        private void Update()
        {
            if (_rect == null) return; // a sample block saved in the editor, never initialised

            Vector2 before = _current;
            _current = Vector2.MoveTowards(_current, _target, _cell / SecondsPerCell * Time.deltaTime);

            // Landing: when a slide that was not a drag ends, squash a little along the way it came.
            if (_current != before)
            {
                _heading = _current - before;
                _moving = true;
            }
            else if (_moving)
            {
                _moving = false;
                if (!_lifted && _exit < 0f) _squash = 1f;
            }

            var offset = Vector2.zero;
            if (_shake > 0f)
            {
                _shake -= Time.deltaTime;
                offset.x = Mathf.Sin(_shake * 70f) * _cell * 0.07f;
            }

            _rect.anchoredPosition = _current + offset;

            if (_exit >= 0f)
            {
                _exit += Time.deltaTime / ExitSeconds;
                float left = Mathf.Clamp01(1f - _exit);
                transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, left);
                _group.alpha = left;
                if (left <= 0f) gameObject.SetActive(false);
                return;
            }

            _lift = Mathf.MoveTowards(_lift, _lifted ? 1.1f : 1f, Time.deltaTime * 1.2f);
            Vector3 scale = Vector3.one * _lift;
            if (_squash > 0f)
            {
                _squash = Mathf.Max(0f, _squash - Time.deltaTime / SquashSeconds);
                float push = Mathf.Sin(Mathf.PI * (1f - _squash)); // 0 -> 1 -> 0
                bool horizontal = Mathf.Abs(_heading.x) >= Mathf.Abs(_heading.y);
                float along = 1f - 0.07f * push;
                float across = 1f + 0.04f * push;
                scale.x *= horizontal ? along : across;
                scale.y *= horizontal ? across : along;
            }

            transform.localScale = scale;
        }

        public void OnPointerDown(PointerEventData eventData) => _game.BeginDrag(this, eventData);

        public void OnDrag(PointerEventData eventData) => _game.ContinueDrag(this, eventData);

        public void OnPointerUp(PointerEventData eventData) => _game.EndDrag(this, eventData);
    }
}
