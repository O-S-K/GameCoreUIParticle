using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameCore.UIParticles.Editor
{
    /// <summary>Shared helpers for the compact "value + mode dropdown" drawers.</summary>
    internal static class UIParticleDrawerUtility
    {
        public const float ModeButtonWidth = 18f;
        public const float Gap = 2f;
        public static readonly GUIContent ModeButtonContent = new GUIContent(string.Empty, "Choose how this value is set");

        /// <summary>Splits the field area into the content rect and the mode button rect at the right.</summary>
        public static void SplitModeButton(Rect field, out Rect content, out Rect button)
        {
            button = new Rect(field.xMax - ModeButtonWidth, field.y, ModeButtonWidth, field.height);
            content = new Rect(field.x, field.y, Mathf.Max(0f, field.width - ModeButtonWidth - Gap), field.height);
        }

        public static void SplitTwo(Rect r, out Rect a, out Rect b)
        {
            float w = (r.width - Gap) * 0.5f;
            a = new Rect(r.x, r.y, w, r.height);
            b = new Rect(r.xMax - w, r.y, w, r.height);
        }

        public static bool ModeButton(Rect button) =>
            EditorGUI.DropdownButton(button, ModeButtonContent, FocusType.Passive, EditorStyles.miniPullDown);

        /// <summary>
        /// Shows a mode menu. The callback receives a fresh SerializedObject over the same targets (the original may be
        /// disposed by the time the menu item is chosen), the property path and the chosen mode.
        /// </summary>
        public static void ShowModeMenu(Rect button, SerializedProperty property, SerializedProperty modeProp, string[] names,
            System.Action<SerializedProperty, int, int> apply)
        {
            Object[] targets = property.serializedObject.targetObjects;
            string path = property.propertyPath;
            int current = modeProp.enumValueIndex;
            bool mixed = modeProp.hasMultipleDifferentValues;

            var menu = new GenericMenu();
            for (int i = 0; i < names.Length; i++)
            {
                int mode = i;
                menu.AddItem(new GUIContent(names[i]), !mixed && current == i, () => ApplyMode(targets, path, mode, apply));
            }
            menu.DropDown(button);
        }

        private static void ApplyMode(Object[] targets, string path, int mode, System.Action<SerializedProperty, int, int> apply)
        {
            if (targets == null || targets.Length == 0) return;
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] == null) return;

            using (var so = new SerializedObject(targets))
            {
                SerializedProperty p = so.FindProperty(path);
                SerializedProperty modeProp = p != null ? p.FindPropertyRelative("Mode") : null;
                if (modeProp == null) return;
                int old = modeProp.enumValueIndex;
                modeProp.enumValueIndex = mode;
                apply?.Invoke(p, old, mode);
                so.ApplyModifiedProperties();
            }
        }

        /// <summary>Gives an empty (or never-created) curve a sensible default so the curve field is usable.</summary>
        public static void EnsureCurve(SerializedProperty curveProp, float start, float end)
        {
            if (curveProp == null || curveProp.propertyType != SerializedPropertyType.AnimationCurve) return;
            AnimationCurve c = curveProp.animationCurveValue;
            if (c == null || c.length == 0) curveProp.animationCurveValue = AnimationCurve.Linear(0f, start, 1f, end);
        }

        public static void FloatCell(Rect r, SerializedProperty p, float min, float max)
        {
            if (p == null) return;
            EditorGUI.showMixedValue = p.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            float v = EditorGUI.FloatField(r, p.floatValue);
            if (EditorGUI.EndChangeCheck()) p.floatValue = Mathf.Clamp(v, min, max);
            EditorGUI.showMixedValue = false;
        }

        public static void IntCell(Rect r, SerializedProperty p, int min, int max)
        {
            if (p == null) return;
            EditorGUI.showMixedValue = p.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int v = EditorGUI.IntField(r, p.intValue);
            if (EditorGUI.EndChangeCheck()) p.intValue = Mathf.Clamp(v, min, max);
            EditorGUI.showMixedValue = false;
        }
    }

    // =========================================================================================================
    // UIParticleValue
    // =========================================================================================================

    /// <summary>One-line drawer for <see cref="UIParticleValue"/>, with a mode dropdown like Unity's MinMaxCurve.</summary>
    [CustomPropertyDrawer(typeof(UIParticleValue))]
    public sealed class UIParticleValueDrawer : PropertyDrawer
    {
        private const float ScaleWidth = 52f;
        private static readonly Color CurveColor = new Color(0.35f, 0.85f, 1f);
        private static readonly string[] ModeNames = { "Constant", "Random Between Two Constants", "Curve", "Random Between Two Curves" };
        private static readonly GUIContent ScaleContent = new GUIContent(string.Empty, "Curve multiplier");

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            label = EditorGUI.BeginProperty(position, label, property);
            Rect field = EditorGUI.PrefixLabel(position, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            SerializedProperty mode = property.FindPropertyRelative("Mode");
            if (mode == null)
            {
                EditorGUI.LabelField(field, "(unsupported data)");
            }
            else
            {
                UIParticleDrawerUtility.SplitModeButton(field, out Rect content, out Rect button);
                DrawContent(content, property, mode);
                if (UIParticleDrawerUtility.ModeButton(button))
                    UIParticleDrawerUtility.ShowModeMenu(button, property, mode, ModeNames, OnModeChanged);
            }

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }

        private static void DrawContent(Rect content, SerializedProperty property, SerializedProperty mode)
        {
            SerializedProperty min = property.FindPropertyRelative("Min");
            SerializedProperty max = property.FindPropertyRelative("Max");
            if (mode.hasMultipleDifferentValues)
            {
                EditorGUI.LabelField(content, "—", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            switch ((UIParticleValueMode)mode.enumValueIndex)
            {
                case UIParticleValueMode.RandomBetweenTwoConstants:
                    UIParticleDrawerUtility.SplitTwo(content, out Rect a, out Rect b);
                    if (min != null) EditorGUI.PropertyField(a, min, GUIContent.none);
                    if (max != null) EditorGUI.PropertyField(b, max, GUIContent.none);
                    break;
                case UIParticleValueMode.Curve:
                    DrawCurves(content, property, false);
                    break;
                case UIParticleValueMode.RandomBetweenTwoCurves:
                    DrawCurves(content, property, true);
                    break;
                default:
                    if (min == null) break;
                    EditorGUI.BeginChangeCheck();
                    EditorGUI.PropertyField(content, min, GUIContent.none);
                    if (EditorGUI.EndChangeCheck() && max != null) max.floatValue = min.floatValue;
                    break;
            }
        }

        private static void DrawCurves(Rect content, SerializedProperty property, bool two)
        {
            SerializedProperty curveMin = property.FindPropertyRelative("CurveMin");
            SerializedProperty curveMax = property.FindPropertyRelative("CurveMax");
            SerializedProperty scale = property.FindPropertyRelative("CurveScale");

            Rect curves = new Rect(content.x, content.y, content.width - ScaleWidth - UIParticleDrawerUtility.Gap, content.height);
            Rect scaleRect = new Rect(content.xMax - ScaleWidth, content.y, ScaleWidth, content.height);

            if (two)
            {
                UIParticleDrawerUtility.SplitTwo(curves, out Rect a, out Rect b);
                if (curveMin != null) EditorGUI.CurveField(a, curveMin, CurveColor, default);
                if (curveMax != null) EditorGUI.CurveField(b, curveMax, CurveColor, default);
            }
            else if (curveMin != null)
            {
                EditorGUI.CurveField(curves, curveMin, CurveColor, default);
            }

            if (scale != null) EditorGUI.PropertyField(scaleRect, scale, ScaleContent);
        }

        private static void OnModeChanged(SerializedProperty p, int oldMode, int newMode)
        {
            SerializedProperty min = p.FindPropertyRelative("Min");
            SerializedProperty max = p.FindPropertyRelative("Max");
            SerializedProperty scale = p.FindPropertyRelative("CurveScale");
            bool wasConstant = oldMode <= (int)UIParticleValueMode.RandomBetweenTwoConstants;
            bool isCurve = newMode >= (int)UIParticleValueMode.Curve;

            if (newMode == (int)UIParticleValueMode.Constant && min != null && max != null)
                max.floatValue = min.floatValue;

            if (!isCurve) return;
            UIParticleDrawerUtility.EnsureCurve(p.FindPropertyRelative("CurveMin"), 1f, 1f);
            UIParticleDrawerUtility.EnsureCurve(p.FindPropertyRelative("CurveMax"), 1f, 0f);
            if (scale == null) return;
            if (wasConstant && min != null && max != null)
            {
                // Keep the magnitude: a curve of 1 now means the old value.
                float magnitude = Mathf.Max(Mathf.Abs(min.floatValue), Mathf.Abs(max.floatValue));
                scale.floatValue = magnitude > 0f ? magnitude : 1f;
            }
            else if (Mathf.Approximately(scale.floatValue, 0f))
            {
                scale.floatValue = 1f;
            }
        }
    }

    // =========================================================================================================
    // UIParticleColor
    // =========================================================================================================

    /// <summary>One-line drawer for <see cref="UIParticleColor"/>, with a mode dropdown like Unity's MinMaxGradient.</summary>
    [CustomPropertyDrawer(typeof(UIParticleColor))]
    public sealed class UIParticleColorDrawer : PropertyDrawer
    {
        private static readonly string[] ModeNames =
            { "Color", "Random Between Two Colors", "Gradient", "Random Between Two Gradients", "Random Color From Gradient" };

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            label = EditorGUI.BeginProperty(position, label, property);
            Rect field = EditorGUI.PrefixLabel(position, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            SerializedProperty mode = property.FindPropertyRelative("Mode");
            if (mode == null)
            {
                EditorGUI.LabelField(field, "(unsupported data)");
            }
            else
            {
                UIParticleDrawerUtility.SplitModeButton(field, out Rect content, out Rect button);
                DrawContent(content, property, mode);
                if (UIParticleDrawerUtility.ModeButton(button))
                    UIParticleDrawerUtility.ShowModeMenu(button, property, mode, ModeNames, OnModeChanged);
            }

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }

        private static void DrawContent(Rect content, SerializedProperty property, SerializedProperty mode)
        {
            if (mode.hasMultipleDifferentValues)
            {
                EditorGUI.LabelField(content, "—", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            SerializedProperty colorMin = property.FindPropertyRelative("ColorMin");
            SerializedProperty colorMax = property.FindPropertyRelative("ColorMax");
            SerializedProperty gradMin = property.FindPropertyRelative("GradientMin");
            SerializedProperty gradMax = property.FindPropertyRelative("GradientMax");

            switch ((UIParticleColorMode)mode.enumValueIndex)
            {
                case UIParticleColorMode.RandomBetweenTwoColors:
                    DrawPair(content, colorMin, colorMax);
                    break;
                case UIParticleColorMode.Gradient:
                case UIParticleColorMode.RandomColorFromGradient:
                    if (gradMin != null) EditorGUI.PropertyField(content, gradMin, GUIContent.none);
                    break;
                case UIParticleColorMode.RandomBetweenTwoGradients:
                    DrawPair(content, gradMin, gradMax);
                    break;
                default:
                    if (colorMin != null) EditorGUI.PropertyField(content, colorMin, GUIContent.none);
                    break;
            }
        }

        private static void DrawPair(Rect content, SerializedProperty a, SerializedProperty b)
        {
            UIParticleDrawerUtility.SplitTwo(content, out Rect ra, out Rect rb);
            if (a != null) EditorGUI.PropertyField(ra, a, GUIContent.none);
            if (b != null) EditorGUI.PropertyField(rb, b, GUIContent.none);
        }

        private static void OnModeChanged(SerializedProperty p, int oldMode, int newMode)
        {
            // Unity's serializer never stores a null Gradient (a missing one is written as a default white gradient),
            // so only the colors need seeding here.
            SerializedProperty colorMin = p.FindPropertyRelative("ColorMin");
            SerializedProperty colorMax = p.FindPropertyRelative("ColorMax");
            if (colorMin == null || colorMax == null) return;
            if (newMode == (int)UIParticleColorMode.RandomBetweenTwoColors && colorMax.colorValue.a <= 0f && colorMax.colorValue.maxColorComponent <= 0f)
                colorMax.colorValue = colorMin.colorValue;
            if (newMode == (int)UIParticleColorMode.Color && colorMin.colorValue.a <= 0f && colorMin.colorValue.maxColorComponent <= 0f)
                colorMin.colorValue = Color.white;
        }
    }

    // =========================================================================================================
    // UIParticleBurst
    // =========================================================================================================

    /// <summary>
    /// Compact one-row drawer for <see cref="UIParticleBurst"/>: Time | Count min - max | Cycles | Interval | Probability.
    /// Column labels come from <see cref="DrawHeader"/> (used by the inspector's burst list).
    /// </summary>
    [CustomPropertyDrawer(typeof(UIParticleBurst))]
    public sealed class UIParticleBurstDrawer : PropertyDrawer
    {
        internal struct Columns
        {
            public Rect Time, CountMin, Dash, CountMax, Cycles, Interval, Probability;
        }

        private const float ColumnGap = 4f;
        private const float DashWidth = 10f;
        /// <summary>Header rects in a ReorderableList start left of the element rects (the drag handle); this aligns them.</summary>
        private const float HeaderHandleOffset = 14f;

        private static readonly GUIContent TimeLabel = new GUIContent("Time", "Seconds after the emitter starts (within one duration loop).");
        private static readonly GUIContent CountLabel = new GUIContent("Count", "Particles per burst, random between min and max.");
        private static readonly GUIContent CyclesLabel = new GUIContent("Cycles", "How many times the burst fires (0 = every Interval forever).");
        private static readonly GUIContent IntervalLabel = new GUIContent("Interval", "Seconds between cycles.");
        private static readonly GUIContent ProbabilityLabel = new GUIContent("Probability", "Chance (0..1) that each cycle fires.");

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            label = EditorGUI.BeginProperty(position, label, property);
            if (label != null && !string.IsNullOrEmpty(label.text)) position = EditorGUI.PrefixLabel(position, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            Columns c = Layout(position);
            SerializedProperty countMin = property.FindPropertyRelative("CountMin");
            SerializedProperty countMax = property.FindPropertyRelative("CountMax");

            UIParticleDrawerUtility.FloatCell(c.Time, property.FindPropertyRelative("Time"), 0f, float.MaxValue);
            UIParticleDrawerUtility.IntCell(c.CountMin, countMin, 0, int.MaxValue);
            EditorGUI.LabelField(c.Dash, "-", EditorStyles.centeredGreyMiniLabel);
            UIParticleDrawerUtility.IntCell(c.CountMax, countMax, 0, int.MaxValue);
            UIParticleDrawerUtility.IntCell(c.Cycles, property.FindPropertyRelative("Cycles"), 0, int.MaxValue);
            UIParticleDrawerUtility.FloatCell(c.Interval, property.FindPropertyRelative("Interval"), 0.01f, float.MaxValue);
            UIParticleDrawerUtility.FloatCell(c.Probability, property.FindPropertyRelative("Probability"), 0f, 1f);

            if (countMin != null && countMax != null && !countMin.hasMultipleDifferentValues && countMax.intValue < countMin.intValue)
                countMax.intValue = countMin.intValue;

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }

        internal static Columns Layout(Rect r)
        {
            float w = Mathf.Max(0f, r.width - ColumnGap * 4f);
            float x = r.x;
            Rect time = Take(r, ref x, w * 0.17f);
            Rect count = Take(r, ref x, w * 0.29f);
            Rect cycles = Take(r, ref x, w * 0.15f);
            Rect interval = Take(r, ref x, w * 0.17f);
            Rect probability = Take(r, ref x, w * 0.22f);

            float half = Mathf.Max(0f, (count.width - DashWidth) * 0.5f);
            return new Columns
            {
                Time = time,
                CountMin = new Rect(count.x, count.y, half, count.height),
                Dash = new Rect(count.x + half, count.y, DashWidth, count.height),
                CountMax = new Rect(count.xMax - half, count.y, half, count.height),
                Cycles = cycles,
                Interval = interval,
                Probability = probability
            };
        }

        private static Rect Take(Rect row, ref float x, float width)
        {
            var r = new Rect(x, row.y, width, row.height);
            x += width + ColumnGap;
            return r;
        }

        /// <summary>Column titles for a list of bursts.</summary>
        internal static void DrawHeader(Rect rect)
        {
            rect.xMin += HeaderHandleOffset;
            Columns c = Layout(rect);
            GUI.Label(c.Time, TimeLabel, EditorStyles.miniLabel);
            GUI.Label(new Rect(c.CountMin.x, c.CountMin.y, c.CountMax.xMax - c.CountMin.x, c.CountMin.height), CountLabel, EditorStyles.miniLabel);
            GUI.Label(c.Cycles, CyclesLabel, EditorStyles.miniLabel);
            GUI.Label(c.Interval, IntervalLabel, EditorStyles.miniLabel);
            GUI.Label(c.Probability, ProbabilityLabel, EditorStyles.miniLabel);
        }

        /// <summary>Reorderable list for <c>Emission.Bursts</c> with a column header; "+" adds a sensible burst.</summary>
        internal static ReorderableList CreateList(SerializedObject serializedObject, SerializedProperty bursts)
        {
            if (serializedObject == null || bursts == null || !bursts.isArray) return null;

            var list = new ReorderableList(serializedObject, bursts, true, true, true, true);
            list.elementHeight = EditorGUIUtility.singleLineHeight + 4f;
            list.drawHeaderCallback = DrawHeader;
            list.drawElementCallback = (rect, index, active, focused) =>
            {
                SerializedProperty array = list.serializedProperty;
                if (array == null || index < 0 || index >= array.arraySize) return;
                rect.y += 2f;
                rect.height = EditorGUIUtility.singleLineHeight;
                EditorGUI.PropertyField(rect, array.GetArrayElementAtIndex(index), GUIContent.none);
            };
            list.onAddCallback = AddBurst;
            return list;
        }

        private static void AddBurst(ReorderableList list)
        {
            SerializedProperty array = list.serializedProperty;
            int index = array.arraySize;
            array.arraySize = index + 1;
            SerializedProperty burst = array.GetArrayElementAtIndex(index);
            SetFloat(burst, "Time", 0f);
            SetInt(burst, "CountMin", 10);
            SetInt(burst, "CountMax", 10);
            SetInt(burst, "Cycles", 1);
            SetFloat(burst, "Interval", 0.1f);
            SetFloat(burst, "Probability", 1f);
            list.index = index;
        }

        private static void SetFloat(SerializedProperty parent, string name, float value)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null) p.floatValue = value;
        }

        private static void SetInt(SerializedProperty parent, string name, int value)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null) p.intValue = value;
        }
    }
}
