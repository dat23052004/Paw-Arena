using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI
{
    /// <summary>Shared switch geometry for the lobby, Settings and events, measured in canvas units.</summary>
    public sealed class LobbySwitch : MonoBehaviour
    {
        private static readonly Color Off = new Color32(17,31,66,255);
        private static readonly Color On = new Color32(80,217,52,255);
        private RectTransform _knob;
        private TMP_Text _text;
        private Image _track;
        private float _progress;
        private bool _value;

        public static void Set(Selectable button, Image track, RectTransform knob, TMP_Text text, bool value)
        {
            if (!button || !knob || !text || !track) return;
            if (!button.TryGetComponent<LobbySwitch>(out var control))
            {
                control = button.gameObject.AddComponent<LobbySwitch>();
                control.Setup(button,track,knob,text);
                control._progress = value ? 1 : 0;
            }
            control._value = value;
            if (!button.gameObject.activeInHierarchy) control._progress = value ? 1 : 0;
            control.Draw();
            control.enabled = control._progress != (value ? 1 : 0);
        }

        private void Setup(Selectable button,Image track,RectTransform knob,TMP_Text text)
        {
            _track = track;
            _knob = knob;
            _text = text;
            button.transition = Selectable.Transition.None;
            track.canvasRenderer.SetColor(Color.white);
            track.rectTransform.sizeDelta = new Vector2(93,47);
            track.preserveAspect = false;
            PlazaStyle.Skin(track,"Frame",1f);
            var edge = track.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color32(5,12,30,255);
            edge.effectDistance = new Vector2(2,-2);
            Center(knob,36,36);
            var circle = knob.GetComponent<Image>();
            circle.color = Color.white;
            circle.raycastTarget = false;
            if (circle.sprite) circle.type = Image.Type.Simple;
            else PlazaStyle.Skin(circle, "Frame");
            knob.SetAsLastSibling();
            Center(text.rectTransform,44,38);
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = false;
            text.fontSize = 21;
            text.characterSpacing = 0;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = Color.white;
            text.raycastTarget = false;
        }

        private static void Center(RectTransform rect,float width,float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
            rect.sizeDelta = new Vector2(width,height);
        }

        private void Update()
        {
            float goal = _value ? 1 : 0;
            _progress = Mathf.MoveTowards(_progress,goal,Time.unscaledDeltaTime*7.5f);
            Draw();
            if (_progress == goal) enabled = false;
        }

        private void Draw()
        {
            float t = Mathf.SmoothStep(0,1,_progress);
            _track.color = Color.Lerp(Off,On,t);
            _knob.anchoredPosition = new Vector2(Mathf.Lerp(-23,23,t),0);
            _text.text = t >= .5f ? "On" : "Off";
            _text.rectTransform.anchoredPosition = new Vector2(t >= .5f ? -19 : 19,0);
            _text.alpha = Mathf.Clamp01(Mathf.Abs(t-.5f)*3);
        }
    }
}
