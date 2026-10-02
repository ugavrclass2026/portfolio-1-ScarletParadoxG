using UnityEngine;
using UnityEngine.UI;

namespace BattingTrainer
{
    /// <summary>A world-space text board (title + rich-text body on a dark background) built entirely in code.</summary>
    public class WorldPanel : MonoBehaviour
    {
        const float PixelsPerMetre = 380f;   // canvas resolution: lower = larger text for a given font size
        const float Margin = 24f;            // px

        Text title, body;
        Image background;

        /// <summary>Creates a panel at position, turned to face lookFrom (usually the batter's eyes).</summary>
        public static WorldPanel Create(string name, Transform parent, Vector3 position, Vector3 lookFrom,
                                        Vector2 sizeMeters, int bodyFontSize, string titleText)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            Vector3 facing = position - lookFrom; facing.y = 0f;
            go.transform.rotation = Quaternion.LookRotation(facing.sqrMagnitude > 1e-4f ? facing : Vector3.forward, Vector3.up);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)go.transform).sizeDelta = sizeMeters * PixelsPerMetre;
            go.transform.localScale = Vector3.one / PixelsPerMetre;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;

            var panel = go.AddComponent<WorldPanel>();
            var bg = new GameObject("Background", typeof(RectTransform));
            bg.transform.SetParent(go.transform, false);
            panel.background = bg.AddComponent<Image>();
            panel.background.color = new Color(0.03f, 0.06f, 0.1f, 0.82f);
            Place((RectTransform)bg.transform, 0f, 0f, 0f, 0f);

            // Title: a strip along the top. Body: everything below it.
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            float titleHeight = bodyFontSize * 1.6f;
            panel.title = MakeText(go.transform, font, Mathf.RoundToInt(bodyFontSize * 1.25f), FontStyle.Bold);
            panel.title.color = new Color(1f, 0.82f, 0.35f);
            panel.title.text = titleText;
            Place(panel.title.rectTransform, Margin, Margin, Margin * 0.5f, -1f, titleHeight);

            panel.body = MakeText(go.transform, font, bodyFontSize, FontStyle.Normal);
            Place(panel.body.rectTransform, Margin, Margin, Margin * 0.5f + titleHeight, Margin * 0.5f);
            return panel;
        }

        static Text MakeText(Transform parent, Font font, int size, FontStyle style)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = TextAnchor.UpperLeft;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.color = Color.white;
            t.lineSpacing = 1.05f;
            return t;
        }

        /// <summary>
        /// Positions a rect inside the panel with margins (px). With height > 0 it is a strip of that
        /// height hanging from the top margin; otherwise it stretches down to the bottom margin.
        /// </summary>
        static void Place(RectTransform rt, float left, float right, float top, float bottom, float height = 0f)
        {
            rt.anchorMin = height > 0f ? new Vector2(0f, 1f) : Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, height > 0f ? -(top + height) : bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Sets the title and/or body text (null leaves that part unchanged).</summary>
        public void Set(string titleText, string bodyText)
        {
            if (titleText != null) title.text = titleText;
            if (bodyText != null) body.text = bodyText;
        }

        public void Tint(Color c) => background.color = c;
    }
}
