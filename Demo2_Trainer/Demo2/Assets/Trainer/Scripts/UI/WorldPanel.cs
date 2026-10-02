using UnityEngine;
using UnityEngine.UI;

namespace BattingTrainer
{
    /// <summary>A world-space text board (title + rich-text body) built entirely in code.</summary>
    public class WorldPanel : MonoBehaviour
    {
        public Text Title;
        public Text Body;
        Image background;

        public static WorldPanel Create(string name, Transform parent, Vector3 position, Vector3 lookFrom,
                                        Vector2 sizeMeters, int bodyFontSize = 34, string title = "")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            Vector3 fwd = position - lookFrom; fwd.y = 0f;
            go.transform.rotation = Quaternion.LookRotation(fwd.sqrMagnitude > 1e-4f ? fwd : Vector3.forward, Vector3.up);

            const float pxPerM = 380f;   // canvas pixels per metre: lower = larger text for a given font size
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = sizeMeters * pxPerM;
            go.transform.localScale = Vector3.one / pxPerM;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;

            var panel = go.AddComponent<WorldPanel>();
            var bg = new GameObject("Background", typeof(RectTransform));
            bg.transform.SetParent(go.transform, false);
            panel.background = bg.AddComponent<Image>();
            panel.background.color = new Color(0.03f, 0.06f, 0.1f, 0.82f);
            Stretch((RectTransform)bg.transform, 0, 0, 0, 0);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            panel.Title = MakeText(go.transform, font, Mathf.RoundToInt(bodyFontSize * 1.25f), FontStyle.Bold, TextAnchor.UpperLeft);
            Stretch(panel.Title.rectTransform, 24, 24, 16, 0);
            panel.Title.rectTransform.anchorMin = new Vector2(0, 1);
            panel.Title.rectTransform.sizeDelta = new Vector2(-48, bodyFontSize * 1.8f);
            panel.Title.rectTransform.anchoredPosition = new Vector2(0, -12);
            panel.Title.color = new Color(1f, 0.82f, 0.35f);
            panel.Title.text = title;

            panel.Body = MakeText(go.transform, font, bodyFontSize, FontStyle.Normal, TextAnchor.UpperLeft);
            Stretch(panel.Body.rectTransform, 24, 24, bodyFontSize * 2.1f + 12, 16);
            return panel;
        }

        static Text MakeText(Transform parent, Font font, int size, FontStyle style, TextAnchor anchor)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = anchor;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.color = Color.white;
            t.lineSpacing = 1.05f;
            return t;
        }

        static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public void Set(string title, string body)
        {
            if (title != null) Title.text = title;
            if (body != null) Body.text = body;
        }

        public void Tint(Color c) { if (background) background.color = c; }
    }
}
