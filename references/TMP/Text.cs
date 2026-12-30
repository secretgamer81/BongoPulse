using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace TMPro
{
    public enum TextAlignmentOptions { Center = 514, MidlineLeft = 4097 }
    public enum TextWrappingModes { NoWrap = 0 }
    public enum FontStyles { }
    public class TMP_FontAsset : ScriptableObject { }

    public abstract class TMP_Text : Graphic
    {
        public new RectTransform rectTransform { get; }
        public TMP_FontAsset font { get; set; }
        public float fontSize { get; set; }
        public float lineSpacing { get; set; }
        public FontStyles fontStyle { get; set; }
        public TextAlignmentOptions alignment { get; set; }
        public bool enableAutoSizing { get; set; }
        public float fontSizeMin { get; set; }
        public float fontSizeMax { get; set; }
        public TextWrappingModes textWrappingMode { get; set; }
        public virtual string text { get; set; }
        public bool isTextOverflowing { get; }
    }

    public class TextMeshProUGUI : TMP_Text { }

    public class TMP_InputField : Selectable
    {
        public enum ContentType { Standard = 0 }
        public enum LineType { SingleLine = 0 }
        public class OnChangeEvent : UnityEvent<string> { }
        public class SubmitEvent : UnityEvent<string> { }
        public OnChangeEvent onValueChanged { get; set; }
        public SubmitEvent onEndEdit { get; set; }
        public SubmitEvent onSubmit { get; set; }
        public int characterLimit { get; set; }
        public ContentType contentType { get; set; }
        public LineType lineType { get; set; }
        public bool readOnly { get; set; }
        public Graphic placeholder { get; }
        public string text { get; set; }
        public void SetTextWithoutNotify(string value) => throw new System.NotSupportedException();
    }
}
