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

        private GameController _game;
        private RectTransform _rect;
        private CanvasGroup _group;
        private float _cell;
        private Vector2 _current;
        private Vector2 _target;
        private float _shake;
        private float _exit = -1f;
        private bool _lifted;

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
            _current = Vector2.MoveTowards(_current, _target, _cell / SecondsPerCell * Time.deltaTime);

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

            float scale = _lifted ? 1.1f : 1f;
            transform.localScale = Vector3.MoveTowards(transform.localScale, Vector3.one * scale, Time.deltaTime * 2f);
        }

        public void OnPointerDown(PointerEventData eventData) => _game.BeginDrag(this, eventData);

        public void OnDrag(PointerEventData eventData) => _game.ContinueDrag(this, eventData);

        public void OnPointerUp(PointerEventData eventData) => _game.EndDrag(this, eventData);
    }
}
