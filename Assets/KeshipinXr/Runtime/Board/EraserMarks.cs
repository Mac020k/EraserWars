using UnityEngine;

namespace KeshipinXr
{
    /// <summary>Marks that stay on an eraser while a card effect lasts. Desk ice and bounce pads are drawn on the desk instead.</summary>
    public sealed class EraserMarks : MonoBehaviour
    {
        LineRenderer grow;
        LineRenderer heavy;
        LineRenderer feet;
        Transform pipA;
        Transform pipB;
        XrEraser eraser;

        public void Bind(XrEraser owner)
        {
            eraser = owner;
            grow = Ring("GrowRing", 0.0016f);
            heavy = Ring("HeavyRing", 0.0045f);
            feet = Ring("FeetMark", 0.0032f);
            pipA = Pip("ShotPip0");
            pipB = Pip("ShotPip1");
            HideAll();
        }

        public void Show(bool grown, bool heavyNow, bool weak, int shotsLeft, bool onIce, bool onBounce, bool reduceEffects, bool reduceFlash)
        {
            if (eraser == null || eraser.Fallen || !eraser.OverBoard)
            {
                HideAll();
                return;
            }

            var size = eraser.SizeScale;
            SetRing(grow, grown, eraser.LengthNow * 0.72f, new Color(1f, 0.86f, 0.42f, reduceFlash ? 0.45f : 0.9f), 0.012f);
            SetRing(heavy, heavyNow, eraser.WidthNow * 0.95f, new Color(0.55f, 0.38f, 0.28f, reduceFlash ? 0.5f : 0.95f), 0.002f);
            if (onIce)
            {
                SetRing(feet, true, eraser.WidthNow * 0.8f, new Color(0.7f, 0.9f, 1f, reduceFlash ? 0.4f : 0.8f), 0.0015f);
            }
            else if (onBounce)
            {
                SetRing(feet, true, eraser.WidthNow * 0.8f, new Color(1f, 0.62f, 0.55f, reduceFlash ? 0.4f : 0.8f), 0.0015f);
            }
            else
            {
                feet.enabled = false;
            }

            pipA.gameObject.SetActive(shotsLeft >= 1);
            pipB.gameObject.SetActive(shotsLeft >= 2);
            var bob = reduceEffects ? 0f : 0.002f * Mathf.Sin(Time.unscaledTime * 4f);
            pipA.localPosition = new Vector3(-0.006f * size, XrEraser.Height * 0.7f + bob, 0f);
            pipB.localPosition = new Vector3(0.006f * size, XrEraser.Height * 0.7f + bob, 0f);
            eraser.SetWeakLook(weak);
        }

        public void HideAll()
        {
            if (grow != null)
            {
                grow.enabled = false;
            }

            if (heavy != null)
            {
                heavy.enabled = false;
            }

            if (feet != null)
            {
                feet.enabled = false;
            }

            if (pipA != null)
            {
                pipA.gameObject.SetActive(false);
            }

            if (pipB != null)
            {
                pipB.gameObject.SetActive(false);
            }

            eraser?.SetWeakLook(false);
        }

        LineRenderer Ring(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.loop = true;
            line.positionCount = 28;
            line.useWorldSpace = false;
            line.widthMultiplier = width;
            line.sharedMaterial = XrMaterials.CreateEffect(Color.white);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.enabled = false;
            return line;
        }

        Transform Pip(string name)
        {
            var pip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pip.name = name;
            pip.transform.SetParent(transform, false);
            pip.transform.localScale = Vector3.one * 0.006f;
            Destroy(pip.GetComponent<Collider>());
            pip.GetComponent<Renderer>().sharedMaterial = XrMaterials.CreateUnlit(new Color(1f, 0.92f, 0.55f));
            pip.SetActive(false);
            return pip.transform;
        }

        static void SetRing(LineRenderer line, bool visible, float radius, Color color, float y)
        {
            line.enabled = visible;
            if (!visible)
            {
                return;
            }

            line.startColor = color;
            line.endColor = color;
            for (var i = 0; i < line.positionCount; i++)
            {
                var angle = i / (float)line.positionCount * Mathf.PI * 2f;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
            }
        }
    }
}
