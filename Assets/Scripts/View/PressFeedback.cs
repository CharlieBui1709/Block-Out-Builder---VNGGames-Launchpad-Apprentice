using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlockOut.View
{
    /// <summary>
    /// Makes a button feel pressed: it shrinks a little and drops by the height of its flat shadow,
    /// so the shadow seems to disappear under it. Put it on the same object as the button's Image.
    /// </summary>
    public sealed class PressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float PressedScale = 0.96f;
        private const float Seconds = 0.08f;

        private RectTransform _rect;
        private Shadow _shadow;
        private Vector2 _shadowRest;
        private Vector2 _restPosition;
        private bool _down;
        private float _amount; // 0 = resting, 1 = fully pressed

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _shadow = GetComponent<Shadow>();
            if (_shadow != null) _shadowRest = _shadow.effectDistance;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_down) return;

            _down = true;
            _restPosition = _rect.anchoredPosition;
        }

        public void OnPointerUp(PointerEventData eventData) => _down = false;

        public void OnPointerExit(PointerEventData eventData) => _down = false;

        private void OnDisable()
        {
            _down = false;
            if (_amount > 0f) Apply(0f);
            _amount = 0f;
        }

        private void Update()
        {
            if (!_down && _amount <= 0f) return;

            _amount = Mathf.MoveTowards(_amount, _down ? 1f : 0f, Time.unscaledDeltaTime / Seconds);
            Apply(_amount);
        }

        private void Apply(float amount)
        {
            _rect.localScale = Vector3.one * Mathf.Lerp(1f, PressedScale, amount);

            float drop = _shadow != null ? Mathf.Abs(_shadowRest.y) : 0f;
            _rect.anchoredPosition = _restPosition + Vector2.down * (drop * amount);
            if (_shadow != null) _shadow.effectDistance = _shadowRest * (1f - amount);
        }
    }
}
