using UnityEngine;
using UnityEngine.UI;

namespace KeshipinXr
{
    public sealed class WorldButton : MonoBehaviour
    {
        public string Id;
        public bool PressedThisFrame { get; private set; }

        Text label;
        Image image;
        Vector3 restScale;
        float pressUntil;
        bool hovered;

        public void Build(string id, string text, Vector2 size, Color color)
        {
            Id = id;
            var rect = gameObject.GetComponent<RectTransform>();
            if (rect == null)
            {
                rect = gameObject.AddComponent<RectTransform>();
            }

            rect.sizeDelta = size;
            image = gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            var button = gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => PressedThisFrame = true);

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(transform, false);
            var textRect = textGo.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            label = textGo.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (label.font == null)
            {
                label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.fontSize = 28;
            label.raycastTarget = false;
            label.text = text;
            restScale = transform.localScale;
        }

        public void SetText(string text)
        {
            if (label != null)
            {
                label.text = text;
            }
        }

        public bool ConsumePress()
        {
            var pressed = PressedThisFrame;
            PressedThisFrame = false;
            return pressed;
        }

        public void Poke(Vector3 worldPoint, bool pressed)
        {
            var local = transform.InverseTransformPoint(worldPoint);
            var rect = (RectTransform)transform;
            hovered = Mathf.Abs(local.x) <= rect.sizeDelta.x * 0.5f && Mathf.Abs(local.y) <= rect.sizeDelta.y * 0.5f && Mathf.Abs(local.z) < 20f;
            if (hovered && pressed)
            {
                PressedThisFrame = true;
                pressUntil = Time.unscaledTime + 0.08f;
            }
        }

        void Update()
        {
            var target = Time.unscaledTime < pressUntil ? restScale * 0.92f : restScale;
            transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
        }
    }

    public static class WorldCanvasFactory
    {
        public static Canvas Create(string name, Transform parent, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            go.transform.localScale = Vector3.one * 0.001f;
            go.AddComponent<CanvasScaler>();
            go.AddComponent<GraphicRaycaster>();
            TryAddTrackedRaycaster(go);
            return canvas;
        }

        static void TryAddTrackedRaycaster(GameObject go)
        {
            var type = System.Type.GetType("UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster, Unity.XR.Interaction.Toolkit");
            if (type != null)
            {
                go.AddComponent(type);
            }
        }
    }
}
