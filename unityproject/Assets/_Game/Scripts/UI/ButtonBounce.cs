using UnityEngine;
using UnityEngine.EventSystems;

namespace Christmas.UI
{
    public class ButtonBounce : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
    {
        float target = 1f;

        public void OnPointerEnter(PointerEventData eventData) => target = 1.05f;
        public void OnPointerExit(PointerEventData eventData) => target = 1f;
        public void OnPointerDown(PointerEventData eventData) => transform.localScale = Vector3.one * 0.94f;

        void OnDisable()
        {
            target = 1f;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        }
    }
}
