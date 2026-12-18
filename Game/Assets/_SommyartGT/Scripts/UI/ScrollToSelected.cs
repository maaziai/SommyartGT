using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SommyartGT.UI
{
    /// <summary>
    /// Keeps the selected button in view inside a ScrollRect, so a gamepad or keyboard can reach
    /// every item in a list that is taller than its panel.
    /// </summary>
    [RequireComponent(typeof(ScrollRect))]
    public class ScrollToSelected : MonoBehaviour
    {
        private ScrollRect _scroll;
        private GameObject _last;

        private void Awake() => _scroll = GetComponent<ScrollRect>();

        private void LateUpdate()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null || selected == _last || !selected.transform.IsChildOf(_scroll.content)) return;
            _last = selected;
            var viewport = (RectTransform)transform;
            var item = (RectTransform)selected.transform;
            Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, item);
            float top = viewport.rect.yMax, bottom = viewport.rect.yMin;
            Vector2 pos = _scroll.content.anchoredPosition;
            if (b.max.y > top) pos.y -= b.max.y - top;
            else if (b.min.y < bottom) pos.y += bottom - b.min.y;
            float max = Mathf.Max(0f, _scroll.content.rect.height - viewport.rect.height);
            pos.y = Mathf.Clamp(pos.y, 0f, max);
            _scroll.content.anchoredPosition = pos;
        }
    }
}
