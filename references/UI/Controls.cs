using UnityEngine.Events;

namespace UnityEngine.UI
{
    public abstract class Graphic : MonoBehaviour
    {
        public virtual Color color { get; set; }
        public virtual bool raycastTarget { get; set; }
        public RectTransform rectTransform { get; }
        public CanvasRenderer canvasRenderer { get; }
    }

    public class Image : Graphic
    {
        public enum Type { }
        public Sprite sprite { get; set; }
        public Type type { get; set; }
        public float pixelsPerUnitMultiplier { get; set; }
    }

    public class Selectable : MonoBehaviour
    {
        public Graphic targetGraphic { get; set; }
        public bool interactable { get; set; }
    }

    public class Button : Selectable
    {
        public class ButtonClickedEvent : UnityEvent { }
        public ButtonClickedEvent onClick { get; }
    }

    public class ToggleGroup : MonoBehaviour { }

    public class Toggle : Selectable
    {
        public class ToggleEvent : UnityEvent<bool> { }
        public ToggleEvent onValueChanged;
        public Graphic graphic;
        public ToggleGroup group { get; set; }
        public bool isOn { get; set; }
        public void SetIsOnWithoutNotify(bool value) => throw new System.NotSupportedException();
    }

    public class Slider : Selectable
    {
        public class SliderEvent : UnityEvent<float> { }
        public SliderEvent onValueChanged { get; }
        public RectTransform handleRect { get; set; }
        public RectTransform fillRect { get; set; }
        public float minValue { get; set; }
        public float maxValue { get; set; }
        public bool wholeNumbers { get; set; }
        public virtual void SetValueWithoutNotify(float value) => throw new System.NotSupportedException();
    }
}
