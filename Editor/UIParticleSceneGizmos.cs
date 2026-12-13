using UnityEditor;
using UnityEngine;

namespace GameCore.UIParticles.Editor
{
    public sealed partial class UIParticleEmitterEditor
    {
        // Called once per selected emitter (target is set to each in turn).
        private void OnSceneGUI()
        {
            var emitter = target as UIParticleEmitter;
            if (emitter == null) return;
            UIParticleSceneGizmos.Draw(emitter);
        }
    }

    /// <summary>Scene view drawing of the emission shape, direction and attractor link, with size handles.</summary>
    internal static class UIParticleSceneGizmos
    {
        private static readonly Color ShapeColor = new Color(0.35f, 0.8f, 1f, 0.95f);
        private static readonly Color InnerColor = new Color(0.35f, 0.8f, 1f, 0.45f);
        private static readonly Color DirectionColor = new Color(1f, 0.85f, 0.3f, 0.95f);
        private static readonly Color WedgeColor = new Color(1f, 0.85f, 0.3f, 0.12f);
        private static readonly Color AttractorColor = new Color(1f, 0.6f, 0.2f, 0.95f);
        private static readonly Vector3[] s_Corners = new Vector3[5];

        public static void Draw(UIParticleEmitter e)
        {
            RectTransform rt = e.rectTransform;
            UIParticleShapeModule shape = e.Shape;
            if (rt == null) return;

            if (shape != null)
            {
                using (new Handles.DrawingScope(ShapeColor, rt.localToWorldMatrix))
                {
                    Vector3 center = shape.Offset;
                    if (!shape.Enabled) DrawPoint(center);
                    else DrawShape(e, shape, rt, center);
                    DrawDirection(shape, rt, center);
                }
            }

            DrawAttractorLink(e, rt);
        }

        // -------------------------------------------------------------------------------------------------
        // Shapes
        // -------------------------------------------------------------------------------------------------

        private static void DrawShape(UIParticleEmitter e, UIParticleShapeModule shape, RectTransform rt, Vector3 center)
        {
            switch (shape.Shape)
            {
                case UIParticleShapeType.Circle: DrawCircle(e, shape, center); break;
                case UIParticleShapeType.Rectangle: DrawRectangle(e, shape, center); break;
                case UIParticleShapeType.Line: DrawLine(e, shape, center); break;
                case UIParticleShapeType.RectTransform: DrawRect(rt.rect, (Vector2)center); break;
                default: DrawPoint(center); break;
            }
        }

        private static void DrawPoint(Vector3 c)
        {
            float s = HandleUtility.GetHandleSize(c) * 0.1f;
            Handles.DrawLine(c + Vector3.left * s, c + Vector3.right * s);
            Handles.DrawLine(c + Vector3.down * s, c + Vector3.up * s);
        }

        private static void DrawCircle(UIParticleEmitter e, UIParticleShapeModule shape, Vector3 c)
        {
            float radius = Mathf.Max(0f, shape.Radius);
            float arc = Mathf.Clamp(shape.Arc, 0f, 360f);
            Vector3 from = Dir(shape.ArcStart);
            Handles.DrawWireArc(c, Vector3.forward, from, arc, radius);

            float thickness = Mathf.Clamp01(shape.RadiusThickness);
            float inner = radius * (1f - thickness);
            if (thickness < 1f && inner > 0.01f)
            {
                using (new Handles.DrawingScope(InnerColor))
                    Handles.DrawWireArc(c, Vector3.forward, from, arc, inner);
            }
            if (arc < 360f)
            {
                Vector3 to = Dir(shape.ArcStart + arc);
                Handles.DrawLine(c + from * inner, c + from * radius);
                Handles.DrawLine(c + to * inner, c + to * radius);
            }

            // Radius handle in the middle of the arc.
            Vector3 mid = Dir(shape.ArcStart + arc * 0.5f);
            float newRadius = SliderValue(c + mid * radius, mid, c);
            if (!float.IsNaN(newRadius))
            {
                Record(e, "Change Emitter Radius");
                e.Shape.Radius = Mathf.Max(0f, newRadius);
                Commit(e);
            }
        }

        private static void DrawRectangle(UIParticleEmitter e, UIParticleShapeModule shape, Vector3 c)
        {
            Vector2 size = shape.Size;
            DrawRect(new Rect((Vector2)c - size * 0.5f, size), Vector2.zero);

            float halfWidth = SliderValue(c + Vector3.right * (size.x * 0.5f), Vector3.right, c);
            if (!float.IsNaN(halfWidth))
            {
                Record(e, "Change Emitter Size");
                e.Shape.Size = new Vector2(Mathf.Max(0f, halfWidth * 2f), e.Shape.Size.y);
                Commit(e);
            }
            float halfHeight = SliderValue(c + Vector3.up * (size.y * 0.5f), Vector3.up, c);
            if (!float.IsNaN(halfHeight))
            {
                Record(e, "Change Emitter Size");
                e.Shape.Size = new Vector2(e.Shape.Size.x, Mathf.Max(0f, halfHeight * 2f));
                Commit(e);
            }
        }

        private static void DrawLine(UIParticleEmitter e, UIParticleShapeModule shape, Vector3 c)
        {
            float half = Mathf.Max(0f, shape.Size.x) * 0.5f;
            Vector3 a = c + Vector3.left * half;
            Vector3 b = c + Vector3.right * half;
            Handles.DrawLine(a, b);
            float tick = HandleUtility.GetHandleSize(c) * 0.06f;
            Handles.DrawLine(a + Vector3.down * tick, a + Vector3.up * tick);
            Handles.DrawLine(b + Vector3.down * tick, b + Vector3.up * tick);

            float newHalf = SliderValue(b, Vector3.right, c);
            if (!float.IsNaN(newHalf))
            {
                Record(e, "Change Emitter Length");
                e.Shape.Size = new Vector2(Mathf.Max(0f, newHalf * 2f), e.Shape.Size.y);
                Commit(e);
            }
        }

        private static void DrawRect(Rect r, Vector2 offset)
        {
            s_Corners[0] = new Vector3(r.xMin + offset.x, r.yMin + offset.y, 0f);
            s_Corners[1] = new Vector3(r.xMax + offset.x, r.yMin + offset.y, 0f);
            s_Corners[2] = new Vector3(r.xMax + offset.x, r.yMax + offset.y, 0f);
            s_Corners[3] = new Vector3(r.xMin + offset.x, r.yMax + offset.y, 0f);
            s_Corners[4] = s_Corners[0];
            Handles.DrawPolyLine(s_Corners);
        }

        // -------------------------------------------------------------------------------------------------
        // Direction
        // -------------------------------------------------------------------------------------------------

        private static void DrawDirection(UIParticleShapeModule shape, RectTransform rt, Vector3 c)
        {
            if (shape.Direction != UIParticleDirectionMode.Angle) return;

            float length = ShapeExtent(shape, rt) + 50f;
            Vector3 dir = Dir(shape.Angle);
            float spread = Mathf.Clamp(shape.Spread, 0f, 360f);

            if (spread > 0f)
            {
                Vector3 start = Dir(shape.Angle - spread * 0.5f);
                using (new Handles.DrawingScope(WedgeColor))
                    Handles.DrawSolidArc(c, Vector3.forward, start, spread, length);
                using (new Handles.DrawingScope(DirectionColor * new Color(1f, 1f, 1f, 0.5f)))
                {
                    Handles.DrawLine(c, c + start * length);
                    Handles.DrawLine(c, c + Dir(shape.Angle + spread * 0.5f) * length);
                }
            }

            using (new Handles.DrawingScope(DirectionColor))
            {
                Vector3 tip = c + dir * length;
                Handles.DrawLine(c, tip);
                float head = Mathf.Min(18f, length * 0.25f);
                Handles.DrawLine(tip, tip - Dir(shape.Angle - 25f) * head);
                Handles.DrawLine(tip, tip - Dir(shape.Angle + 25f) * head);
            }
        }

        private static float ShapeExtent(UIParticleShapeModule shape, RectTransform rt)
        {
            if (!shape.Enabled) return 30f;
            switch (shape.Shape)
            {
                case UIParticleShapeType.Circle: return Mathf.Max(30f, shape.Radius);
                case UIParticleShapeType.Rectangle: return Mathf.Max(30f, Mathf.Max(shape.Size.x, shape.Size.y) * 0.5f);
                case UIParticleShapeType.Line: return 60f;
                case UIParticleShapeType.RectTransform: return Mathf.Max(30f, Mathf.Max(rt.rect.width, rt.rect.height) * 0.5f);
                default: return 30f;
            }
        }

        // -------------------------------------------------------------------------------------------------
        // Attractor
        // -------------------------------------------------------------------------------------------------

        private static void DrawAttractorLink(UIParticleEmitter e, RectTransform rt)
        {
            UIParticleAttractorModule a = e.Attractor;
            if (a == null || !a.Enabled) return;

            Vector2 offset = e.Shape != null ? e.Shape.Offset : Vector2.zero;
            Vector3 from = rt.TransformPoint(offset);
            using (new Handles.DrawingScope(AttractorColor, Matrix4x4.identity))
            {
                if (a.Target != null)
                {
                    Vector3 to = a.Target.TransformPoint(a.Target.rect.center);
                    Handles.DrawDottedLine(from, to, 4f);
                    float s = HandleUtility.GetHandleSize(to) * 0.08f;
                    Handles.DrawWireDisc(to, Vector3.forward, s);
                }
                else if (a.WorldTarget != null)
                {
                    Handles.Label(from, "Attractor → " + a.WorldTarget.name + " (world)");
                }
            }
        }

        // -------------------------------------------------------------------------------------------------
        // Handle helpers
        // -------------------------------------------------------------------------------------------------

        /// <summary>
        /// Dot handle that slides along <paramref name="axis"/>; returns the new distance from <paramref name="center"/>
        /// along the axis, or NaN when unchanged.
        /// </summary>
        private static float SliderValue(Vector3 position, Vector3 axis, Vector3 center)
        {
            float size = HandleUtility.GetHandleSize(position) * 0.06f;
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.Slider(position, axis, size, Handles.DotHandleCap, 0f);
            if (!EditorGUI.EndChangeCheck()) return float.NaN;
            return Vector3.Dot(moved - center, axis.normalized);
        }

        private static void Record(UIParticleEmitter e, string name) => Undo.RecordObject(e, name);

        private static void Commit(UIParticleEmitter e)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(e);
            e.SetVerticesDirty();
            UIParticleEditorPreview.ScheduleRestart();
        }

        private static Vector3 Dir(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(r), Mathf.Sin(r), 0f);
        }
    }
}
