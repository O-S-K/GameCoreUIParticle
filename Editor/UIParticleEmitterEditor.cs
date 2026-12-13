using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameCore.UIParticles.Editor
{
    /// <summary>
    /// Inspector for <see cref="UIParticleEmitter"/> in the style of the ParticleSystem inspector: source header,
    /// playback strip with Edit Mode preview, presets, and collapsible modules.
    /// </summary>
    [CustomEditor(typeof(UIParticleEmitter)), CanEditMultipleObjects]
    public sealed partial class UIParticleEmitterEditor : UnityEditor.Editor
    {
        private const string FoldPrefix = "GameCore.UIParticle.Fold.";
        private const int TrailVertexBudget = 20000;

        private static GUIStyle s_BoldFoldout;
        private static GUIStyle BoldFoldout => s_BoldFoldout ??= new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };

        private static Color HeaderColor => EditorGUIUtility.isProSkin ? new Color(0.23f, 0.23f, 0.23f) : new Color(0.82f, 0.82f, 0.82f);
        private static Color HeaderLineColor => EditorGUIUtility.isProSkin ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.6f, 0.6f, 0.6f);

        private SerializedProperty _sprite, _texture, _material, _color, _raycastTarget, _maskable;
        private SerializedProperty _main, _emission, _shape, _velocity, _noise, _colorOverLifetime, _sizeOverLifetime;
        private SerializedProperty _rotation, _textureSheet, _attractor, _trail, _subEmitters, _events;
        private ReorderableList _bursts;

        // -------------------------------------------------------------------------------------------------
        // Lifecycle
        // -------------------------------------------------------------------------------------------------

        private void OnEnable()
        {
            SerializedObject so = serializedObject;
            _sprite = so.FindProperty("_sprite");
            _texture = so.FindProperty("_texture");
            _material = so.FindProperty("m_Material");
            _color = so.FindProperty("m_Color");
            _raycastTarget = so.FindProperty("m_RaycastTarget");
            _maskable = so.FindProperty("m_Maskable");

            _main = so.FindProperty("Main");
            _emission = so.FindProperty("Emission");
            _shape = so.FindProperty("Shape");
            _velocity = so.FindProperty("Velocity");
            _noise = so.FindProperty("Noise");
            _colorOverLifetime = so.FindProperty("ColorOverLifetime");
            _sizeOverLifetime = so.FindProperty("SizeOverLifetime");
            _rotation = so.FindProperty("Rotation");
            _textureSheet = so.FindProperty("TextureSheet");
            _attractor = so.FindProperty("Attractor");
            _trail = so.FindProperty("Trail");
            _subEmitters = so.FindProperty("SubEmitters");
            _events = so.FindProperty("Events");

            _bursts = UIParticleBurstDrawer.CreateList(so, Rel(_emission, "Bursts"));

            UIParticleEditorPreview.RepaintRequested += Repaint;
            UIParticleEditorPreview.Register(targets);
        }

        private void OnDisable()
        {
            UIParticleEditorPreview.RepaintRequested -= Repaint;
            UIParticleEditorPreview.Unregister(targets);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUI.BeginChangeCheck();
            DrawCanvasWarning();
            DrawSourceSection();
            bool changed = EditorGUI.EndChangeCheck();

            EditorGUILayout.Space(4f);
            DrawPlaybackStrip(); // buttons here must not count as data changes
            EditorGUILayout.Space(4f);

            EditorGUI.BeginChangeCheck();
            DrawModules();
            changed |= EditorGUI.EndChangeCheck();

            if (serializedObject.ApplyModifiedProperties() || changed)
                UIParticleEditorPreview.ScheduleRestart();
        }

        // -------------------------------------------------------------------------------------------------
        // Header
        // -------------------------------------------------------------------------------------------------

        private void DrawCanvasWarning()
        {
            foreach (UIParticleEmitter e in Emitters())
            {
                if (EditorUtility.IsPersistent(e)) continue;
                if (e.GetComponentInParent<Canvas>(true) != null) continue;
                EditorGUILayout.HelpBox("This emitter is not under a Canvas: nothing will be drawn. Move it under a Canvas.", MessageType.Warning);
                return;
            }
        }

        private void DrawSourceSection()
        {
            Prop(_sprite, "Sprite", "Preferred source. Atlas UVs are respected.");
            Prop(_texture, "Texture", "Used only when Sprite is empty.");

            if (_sprite != null && _texture != null && !_sprite.hasMultipleDifferentValues && !_texture.hasMultipleDifferentValues)
            {
                bool hasSprite = _sprite.objectReferenceValue != null;
                bool hasTexture = _texture.objectReferenceValue != null;
                if (hasSprite && hasTexture)
                    EditorGUILayout.HelpBox("Sprite wins: Texture is ignored while a Sprite is assigned.", MessageType.Info);
                else if (!hasSprite && !hasTexture)
                    EditorGUILayout.LabelField("No Sprite or Texture: particles draw as white quads.", EditorStyles.miniLabel);
            }

            Prop(_color, "Color", "Tint multiplied with every particle color.");
            Prop(_material, "Material", "Optional UI material (default UI shader when empty).");
            Prop(_raycastTarget, "Raycast Target", "Usually off: particles should not block clicks.");
            Prop(_maskable, "Maskable", "Clip by Mask / RectMask2D parents.");
        }

        // -------------------------------------------------------------------------------------------------
        // Playback strip
        // -------------------------------------------------------------------------------------------------

        private void DrawPlaybackStrip()
        {
            var first = target as UIParticleEmitter;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool running = first != null && first.IsPlaying && !first.IsPaused;
                    if (GUILayout.Button(running ? "Pause" : "Play", EditorStyles.miniButtonLeft, GUILayout.Width(56f)))
                    {
                        if (running) UIParticleEditorPreview.Pause(targets);
                        else UIParticleEditorPreview.Play(targets);
                    }
                    if (GUILayout.Button("Restart", EditorStyles.miniButtonMid, GUILayout.Width(56f)))
                        UIParticleEditorPreview.Restart(targets);
                    if (GUILayout.Button("Stop", EditorStyles.miniButtonRight, GUILayout.Width(56f)))
                        UIParticleEditorPreview.Stop(targets);

                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(new GUIContent("Save as Style…", "Save these settings, sprite and tint as a UIParticleStyleAsset you can reuse (fx.Fly(styleAsset, ...))."),
                            EditorStyles.miniButton, GUILayout.Width(100f)))
                        SaveAsStyleAsset();
                    if (EditorGUILayout.DropdownButton(new GUIContent("Presets ▾", "Replace all module settings with a preset (undoable)."),
                            FocusType.Passive, EditorStyles.miniButton, GUILayout.Width(80f)))
                        ShowPresetMenu(GUILayoutUtility.GetLastRect());
                }

                if (!Application.isPlaying)
                {
                    bool enabled = UIParticleEditorPreview.Enabled;
                    bool next = EditorGUILayout.ToggleLeft(new GUIContent("Preview in Edit Mode",
                        "Simulate the selected emitter in Edit Mode. Nothing is saved into the scene."), enabled);
                    if (next != enabled) UIParticleEditorPreview.Enabled = next;
                }

                DrawPlaybackInfo(first);
            }
        }

        private static void DrawPlaybackInfo(UIParticleEmitter first)
        {
            if (first == null) return;
            int max = first.Main != null ? first.Main.MaxParticles : 0;
            string state = first.IsPaused ? "  (paused)" : first.IsPlaying ? string.Empty : "  (stopped)";
            EditorGUILayout.LabelField($"Time {first.Time:0.00} s    Particles {first.ParticleCount} / {max}{state}", EditorStyles.miniLabel);
        }

        private void ShowPresetMenu(Rect buttonRect)
        {
            var menu = new GenericMenu();
            foreach (UIParticlePresets.Preset preset in Enum.GetValues(typeof(UIParticlePresets.Preset)))
            {
                UIParticlePresets.Preset chosen = preset;
                string text = ObjectNames.NicifyVariableName(preset.ToString()) + "   —   " + UIParticlePresets.Describe(preset);
                menu.AddItem(new GUIContent(text), false, () => ApplyPresetToTargets(chosen));
            }
            menu.DropDown(buttonRect);
        }

        private void SaveAsStyleAsset()
        {
            var emitter = target as UIParticleEmitter;
            if (emitter == null) return;
            string path = EditorUtility.SaveFilePanelInProject("Save UI Particle Style", emitter.name.Replace(" ", "") + "Style", "asset",
                "Where should the style asset be saved?");
            if (string.IsNullOrEmpty(path)) return;
            var asset = ScriptableObject.CreateInstance<UIParticleStyleAsset>();
            asset.CaptureFrom(emitter);
            asset.Emission.Enabled = true; // keep the emitter's own emission; Fly() disables it when flying
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(asset);
        }

        private void ApplyPresetToTargets(UIParticlePresets.Preset preset)
        {
            foreach (UIParticleEmitter e in Emitters())
                UIParticleEditorUtility.ApplyPreset(e, preset, "Apply UI Particle Preset");
            serializedObject.Update();
            UIParticleEditorPreview.Restart(targets);
            Repaint();
        }

        // -------------------------------------------------------------------------------------------------
        // Modules
        // -------------------------------------------------------------------------------------------------

        private void DrawModules()
        {
            Module("Main", "Main", _main, DrawMain, null, true);
            Module("Emission", "Emission", _emission, DrawEmission, WarnEmission);
            Module("Shape", "Shape", _shape, DrawShape);
            Module("Velocity", "Velocity over Lifetime", _velocity, DrawVelocity);
            Module("Noise", "Noise", _noise, DrawNoise);
            Module("ColorOverLifetime", "Color over Lifetime", _colorOverLifetime, m => Field(m, "Color", "Color", "Multiplies the start color over the particle's life."));
            Module("SizeOverLifetime", "Size over Lifetime", _sizeOverLifetime, DrawSizeOverLifetime);
            Module("Rotation", "Rotation over Lifetime", _rotation, m => Field(m, "AngularVelocity", "Angular Velocity", "Degrees per second."));
            Module("TextureSheet", "Texture Sheet Animation", _textureSheet, DrawTextureSheet, WarnTextureSheet);
            Module("Attractor", "Attractor", _attractor, DrawAttractor, WarnAttractor);
            Module("Trail", "Trails", _trail, DrawTrail, WarnTrail);
            Module("SubEmitters", "Sub-Emitters", _subEmitters, DrawSubEmitters, WarnSubEmitters);
            Module("Events", "Events", _events, DrawEvents);
        }

        private void Module(string id, string title, SerializedProperty module, Action<SerializedProperty> body,
            Action<SerializedProperty> warnings = null, bool defaultOpen = false)
        {
            if (module == null) return;
            SerializedProperty enabled = module.FindPropertyRelative("Enabled");
            bool open = ModuleHeader(id, title, enabled, defaultOpen);
            warnings?.Invoke(module);
            if (!open)
            {
                GUILayout.Space(1f);
                return;
            }

            bool dim = enabled != null && !enabled.hasMultipleDifferentValues && !enabled.boolValue;
            Color previous = GUI.color;
            if (dim) GUI.color = new Color(previous.r, previous.g, previous.b, previous.a * 0.5f);
            EditorGUI.indentLevel++;
            EditorGUILayout.Space(2f);
            body(module);
            EditorGUILayout.Space(4f);
            EditorGUI.indentLevel--;
            GUI.color = previous;
        }

        /// <summary>Header row: [enable toggle] [foldout title]. Returns the fold state (stored in SessionState).</summary>
        private static bool ModuleHeader(string id, string title, SerializedProperty enabled, bool defaultOpen)
        {
            Rect row = GUILayoutUtility.GetRect(16f, 22f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(row, HeaderColor);
            EditorGUI.DrawRect(new Rect(row.x, row.yMax - 1f, row.width, 1f), HeaderLineColor);

            float x = row.x + 4f;
            if (enabled != null)
            {
                var toggleRect = new Rect(x, row.y + 3f, 16f, 16f);
                EditorGUI.BeginProperty(toggleRect, GUIContent.none, enabled);
                EditorGUI.showMixedValue = enabled.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                bool value = EditorGUI.Toggle(toggleRect, enabled.boolValue);
                if (EditorGUI.EndChangeCheck()) enabled.boolValue = value;
                EditorGUI.showMixedValue = false;
                EditorGUI.EndProperty();
                x += 20f;
            }

            string key = FoldPrefix + id;
            bool open = SessionState.GetBool(key, defaultOpen);
            var foldRect = new Rect(x, row.y + 2f, row.xMax - x - 2f, 18f);
            int indent = EditorGUI.indentLevel;
            bool hierarchyMode = EditorGUIUtility.hierarchyMode;
            EditorGUI.indentLevel = 0;
            EditorGUIUtility.hierarchyMode = false; // draw the arrow inside the rect, not in the left margin
            bool next = EditorGUI.Foldout(foldRect, open, title, true, BoldFoldout);
            EditorGUIUtility.hierarchyMode = hierarchyMode;
            EditorGUI.indentLevel = indent;
            if (next != open) SessionState.SetBool(key, next);
            return next;
        }

        // ----- Main --------------------------------------------------------------------------------------

        private void DrawMain(SerializedProperty m)
        {
            Field(m, "Duration", "Duration", "Seconds of one emission cycle.");
            Field(m, "Looping");
            if (Bool(m, "Looping")) Field(m, "Prewarm", "Prewarm", "Start as if one full cycle had already played.");
            Field(m, "StartDelay", "Start Delay", "Seconds before emission starts.");
            Field(m, "StartLifetime", "Start Lifetime", "Seconds each particle lives.");
            Field(m, "StartSpeed", "Start Speed", "Canvas units (UI pixels) per second.");

            bool separate = Bool(m, "SeparateAxesSize");
            Field(m, "SeparateAxesSize", "Separate Axes Size", "Set width and height independently.");
            Field(m, "StartSize", separate ? "Start Size X" : "Start Size", "Canvas units.");
            if (separate) Field(m, "StartSizeY", "Start Size Y", "Canvas units.");
            Field(m, "StartRotation", "Start Rotation", "Degrees.");
            Field(m, "AlignToDirection", "Align To Direction", "Rotate each particle to face its velocity.");
            Field(m, "StretchBySpeed", "Stretch By Speed", "Stretch each particle along its velocity (motion blur look).");
            SerializedProperty stretch = m.FindPropertyRelative("StretchBySpeed");
            if (stretch != null && stretch.boolValue)
            {
                EditorGUI.indentLevel++;
                Field(m, "StretchAmount", "Amount", "Extra length per 1000 canvas units/s (1 = twice as long at 1000 units/s).");
                Field(m, "MaxStretch", "Max Stretch", "Longest stretch as a multiple of the particle's width.");
                EditorGUI.indentLevel--;
            }
            Field(m, "StartColor", "Start Color");
            Field(m, "Gravity", "Gravity", "Constant acceleration in canvas units/s² (e.g. 0, -900 = falling).");

            EditorGUILayout.Space(2f);
            Field(m, "SimulationSpace", "Simulation Space", "Local: particles move with the emitter. Canvas: they stay where they were born.");
            Field(m, "TimeMode", "Time Mode", "Unscaled keeps playing while Time.timeScale is 0 (pause menus).");
            Field(m, "SimulationSpeed", "Simulation Speed");
            Field(m, "MaxParticles", "Max Particles", "Hard cap; memory is allocated up front.");
            Field(m, "PlayOnEnable", "Play On Enable");
            Field(m, "StopAction", "Stop Action", "What happens when the emitter finishes.");
            Field(m, "RandomSeed", "Random Seed", "0 = new random particles every play.");

            ClampInt(m, "MaxParticles", 1);
            ClampFloat(m, "Duration", 0.05f);
            ClampFloat(m, "SimulationSpeed", 0f);
        }

        // ----- Emission ----------------------------------------------------------------------------------

        private void DrawEmission(SerializedProperty m)
        {
            Field(m, "RateOverTime", "Rate over Time", "Particles per second, evaluated over the duration.");
            Field(m, "RateOverDistance", "Rate over Distance", "Particles per canvas unit the emitter moves.");
            ClampFloat(m, "RateOverDistance", 0f);

            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField("Bursts");
            if (_bursts == null)
            {
                Field(m, "Bursts");
                return;
            }
            Rect r = EditorGUI.IndentedRect(GUILayoutUtility.GetRect(0f, _bursts.GetHeight(), GUILayout.ExpandWidth(true)));
            _bursts.DoList(r);
        }

        private void WarnEmission(SerializedProperty m)
        {
            foreach (UIParticleEmitter e in Emitters())
            {
                if (e.Emission == null || e.Main == null || e.Emission.Bursts == null) continue;
                int largest = 0;
                foreach (UIParticleBurst b in e.Emission.Bursts) largest = Mathf.Max(largest, Mathf.Max(b.CountMin, b.CountMax));
                if (largest <= e.Main.MaxParticles) continue;
                EditorGUILayout.HelpBox($"Max Particles ({e.Main.MaxParticles}) is lower than the largest burst ({largest}): part of the burst is dropped.", MessageType.Warning);
                return;
            }
        }

        // ----- Shape -------------------------------------------------------------------------------------

        private void DrawShape(SerializedProperty m)
        {
            Field(m, "Shape");
            var shape = (UIParticleShapeType)EnumIndex(m, "Shape");
            switch (shape)
            {
                case UIParticleShapeType.Circle:
                    Field(m, "Radius", "Radius", "Canvas units.");
                    Field(m, "RadiusThickness", "Radius Thickness", "0 = emit on the edge only, 1 = anywhere inside.");
                    Field(m, "Arc", "Arc", "Degrees of the circle used.");
                    Field(m, "ArcStart", "Arc Start", "Degrees (0 = right, 90 = up).");
                    Field(m, "Uniform", "Uniform", "Spread particles evenly along the arc instead of randomly.");
                    ClampFloat(m, "Radius", 0f);
                    break;
                case UIParticleShapeType.Rectangle:
                    Field(m, "Size", "Size", "Rectangle width and height in canvas units.");
                    Field(m, "EmitFrom", "Emit From");
                    break;
                case UIParticleShapeType.Line:
                    SerializedProperty length = Rel(Rel(m, "Size"), "x");
                    Prop(length, "Length", "Line length in canvas units (along X).");
                    Field(m, "Uniform", "Uniform", "Spread particles evenly along the line instead of randomly.");
                    break;
                case UIParticleShapeType.RectTransform:
                    Field(m, "EmitFrom", "Emit From", "Emit inside this RectTransform's rect or on its edges.");
                    break;
            }

            EditorGUILayout.Space(2f);
            Field(m, "Direction", "Direction");
            var direction = (UIParticleDirectionMode)EnumIndex(m, "Direction");
            if (direction == UIParticleDirectionMode.Angle) Field(m, "Angle", "Angle", "Degrees (0 = right, 90 = up).");
            if (direction != UIParticleDirectionMode.Random) Field(m, "Spread", "Spread", "Degrees of random spread around the direction.");
            Field(m, "Offset", "Offset", "Shape center offset in canvas units.");
        }

        // ----- Velocity / Noise / Size -------------------------------------------------------------------

        private static void DrawVelocity(SerializedProperty m)
        {
            Field(m, "LinearX", "Linear X", "Added velocity in canvas units per second.");
            Field(m, "LinearY", "Linear Y", "Added velocity in canvas units per second.");
            Field(m, "Orbital", "Orbital", "Degrees per second around the emitter center.");
            Field(m, "Radial", "Radial", "Units per second away from (+) or toward (-) the center.");
            Field(m, "Drag", "Drag", "0 = no drag; higher slows particles down.");
            Field(m, "SpeedModifier", "Speed Modifier", "Multiplies the particle's own speed (1 = unchanged).");
        }

        private static void DrawNoise(SerializedProperty m)
        {
            Field(m, "Strength", "Strength", "Canvas units per second of push.");
            Field(m, "Frequency");
            Field(m, "ScrollSpeed", "Scroll Speed");
            Field(m, "Octaves");
            Field(m, "StrengthOverLifetime", "Strength over Lifetime", "Scales the strength over the particle's life.");
        }

        private static void DrawSizeOverLifetime(SerializedProperty m)
        {
            bool separate = Bool(m, "SeparateAxes");
            Field(m, "SeparateAxes", "Separate Axes");
            Field(m, "Size", separate ? "Size X" : "Size", "Multiplier over the particle's life.");
            if (separate) Field(m, "SizeY", "Size Y", "Multiplier over the particle's life.");
        }

        // ----- Texture sheet -----------------------------------------------------------------------------

        private static void DrawTextureSheet(SerializedProperty m)
        {
            Field(m, "TilesX", "Tiles X");
            Field(m, "TilesY", "Tiles Y");
            ClampInt(m, "TilesX", 1);
            ClampInt(m, "TilesY", 1);
            Field(m, "Mode");
            var mode = (UIParticleSheetMode)EnumIndex(m, "Mode");
            if (mode == UIParticleSheetMode.FramesPerSecond) Field(m, "FramesPerSecond", "Frames per Second");
            if (mode == UIParticleSheetMode.OverLifetime) Field(m, "Cycles", "Cycles", "How many times the animation plays over the particle's life.");
            if (mode != UIParticleSheetMode.RandomFrame) Field(m, "RandomStartFrame", "Random Start Frame");
            Field(m, "FrameCount", "Frame Count", "Use only the first N frames (0 = all).");
            ClampInt(m, "FrameCount", 0);
        }

        private void WarnTextureSheet(SerializedProperty m)
        {
            foreach (UIParticleEmitter e in Emitters())
            {
                UIParticleTextureSheetModule sheet = e.TextureSheet;
                if (sheet == null || !sheet.Enabled || (sheet.TilesX <= 1 && sheet.TilesY <= 1)) continue;
                if (e.Sprite != null || e.Texture != null) continue;
                EditorGUILayout.HelpBox("Texture sheet has more than one tile but no Sprite or Texture is assigned.", MessageType.Warning);
                return;
            }
        }

        // ----- Attractor ---------------------------------------------------------------------------------

        private static void DrawAttractor(SerializedProperty m)
        {
            Field(m, "Target", "Target", "UI target. Takes priority over World Target.");
            Field(m, "WorldTarget", "World Target", "3D transform projected through World Camera.");
            SerializedProperty target = Rel(m, "Target");
            SerializedProperty world = Rel(m, "WorldTarget");
            bool usesWorld = world != null && (world.hasMultipleDifferentValues || world.objectReferenceValue != null)
                             && (target == null || target.objectReferenceValue == null);
            if (usesWorld) Field(m, "WorldCamera", "World Camera", "Camera.main when empty.");

            EditorGUILayout.Space(2f);
            Field(m, "StartMode", "Start Mode");
            if ((UIParticleAttractorStart)EnumIndex(m, "StartMode") == UIParticleAttractorStart.AtLifetimeFraction)
                Field(m, "DelayNormalized", "Delay (Life Fraction)", "Start flying at this fraction (0..1) of the particle's life.");
            else
                Field(m, "Delay", "Delay", "Seconds of life before the particle starts flying.");
            Field(m, "FlightTime", "Flight Time", "Seconds the flight takes.");
            Field(m, "Ease", "Ease", "Progress over the flight. Ease-in accelerates into the target.");

            Field(m, "Path");
            var path = (UIParticleAttractorPath)EnumIndex(m, "Path");
            if (path != UIParticleAttractorPath.Straight) Field(m, "Curvature", "Curvature", "Arc bend as a fraction of the distance.");
            if (path == UIParticleAttractorPath.Spiral) Field(m, "SpiralTurns", "Spiral Turns");
            if (path == UIParticleAttractorPath.Wave) Field(m, "SpiralTurns", "Waves");

            Field(m, "SizeOverFlight", "Size over Flight", "Size multiplier over the flight.");
            Field(m, "KillOnArrive", "Kill On Arrive");
            Field(m, "TargetPunch", "Target Punch", "Punch-scale the target on every arrival (0 = off).");
        }

        private void WarnAttractor(SerializedProperty m)
        {
            foreach (UIParticleEmitter e in Emitters())
            {
                UIParticleAttractorModule a = e.Attractor;
                if (a == null || !a.Enabled || a.Target != null || a.WorldTarget != null) continue;
                EditorGUILayout.HelpBox("Attractor is enabled but has no Target or World Target (FlyTo / SetAttractorTarget can set one at runtime).", MessageType.Warning);
                return;
            }
        }

        // ----- Trail -------------------------------------------------------------------------------------

        private static void DrawTrail(SerializedProperty m)
        {
            Field(m, "Lifetime", "Lifetime", "Seconds of history each trail keeps.");
            Field(m, "MinVertexDistance", "Min Vertex Distance", "Canvas units a particle moves before a new point is added.");
            Field(m, "MaxPoints", "Max Points", "Points kept per trail (memory = Max Particles x Max Points).");
            Field(m, "Ratio", "Ratio", "Fraction of particles that get a trail.");
            Field(m, "WidthOverTrail", "Width over Trail", "Width multiplier from head (0) to tail (1), times the particle size.");
            Field(m, "InheritParticleColor", "Inherit Particle Color");
            Field(m, "ColorOverTrail", "Color over Trail");
            Field(m, "Texture", "Texture", "White when empty.");
            Field(m, "Material");
            ClampFloat(m, "Lifetime", 0.01f);
            ClampFloat(m, "MinVertexDistance", 0f);
        }

        private void WarnTrail(SerializedProperty m)
        {
            foreach (UIParticleEmitter e in Emitters())
            {
                if (e.Trail == null || !e.Trail.Enabled || e.Main == null) continue;
                long points = (long)e.Main.MaxParticles * e.Trail.MaxPoints;
                if (points <= TrailVertexBudget) continue;
                EditorGUILayout.HelpBox($"Trails reserve Max Particles x Max Points = {points} points (> {TrailVertexBudget}). Lower one of them.", MessageType.Warning);
                return;
            }
        }

        // ----- Sub-emitters / Events ---------------------------------------------------------------------

        private static void DrawSubEmitters(SerializedProperty m)
        {
            EditorGUILayout.LabelField("Assign other UI Particle Emitters (usually children with Looping and Play On Enable off).", EditorStyles.wordWrappedMiniLabel);
            SubEmitterRow(m, "OnBirth", "OnBirthCount", "On Birth");
            SubEmitterRow(m, "OnDeath", "OnDeathCount", "On Death");
            SubEmitterRow(m, "OnArrive", "OnArriveCount", "On Arrive");
        }

        private static void SubEmitterRow(SerializedProperty m, string emitterName, string countName, string label)
        {
            SerializedProperty emitter = Rel(m, emitterName);
            SerializedProperty count = Rel(m, countName);
            if (emitter == null) return;
            Rect row = EditorGUILayout.GetControlRect();
            Rect field = EditorGUI.PrefixLabel(row, new GUIContent(label));
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            const float countWidth = 48f;
            EditorGUI.PropertyField(new Rect(field.x, field.y, field.width - countWidth - 4f, field.height), emitter, GUIContent.none);
            if (count != null)
            {
                EditorGUI.PropertyField(new Rect(field.xMax - countWidth, field.y, countWidth, field.height), count, new GUIContent(string.Empty, "Particles emitted per event"));
                if (!count.hasMultipleDifferentValues && count.intValue < 0) count.intValue = 0;
            }
            EditorGUI.indentLevel = indent;
        }

        private void WarnSubEmitters(SerializedProperty m)
        {
            foreach (UIParticleEmitter e in Emitters())
            {
                UIParticleSubEmitterModule s = e.SubEmitters;
                if (s == null || !s.Enabled) continue;
                if (s.OnBirth == e || s.OnDeath == e || s.OnArrive == e)
                {
                    EditorGUILayout.HelpBox("An emitter cannot be its own sub-emitter.", MessageType.Error);
                    return;
                }
                if (s.OnBirth == null && s.OnDeath == null && s.OnArrive == null)
                {
                    EditorGUILayout.HelpBox("Sub-Emitters is enabled but no emitter is assigned.", MessageType.Info);
                    return;
                }
            }
        }

        private static void DrawEvents(SerializedProperty m)
        {
            Field(m, "OnPlay", "On Play");
            Field(m, "OnFinished", "On Finished", "Emission ended and the last particle is gone.");
            Field(m, "OnParticleArrived", "On Particle Arrived", "A particle reached the attractor target (argument = arrivals so far).");
            Field(m, "OnFirstParticleArrived", "On First Particle Arrived");
            Field(m, "OnLastParticleArrived", "On Last Particle Arrived", "Every particle of this play has arrived or died.");
        }

        // -------------------------------------------------------------------------------------------------
        // Helpers
        // -------------------------------------------------------------------------------------------------

        private IEnumerable<UIParticleEmitter> Emitters()
        {
            Object[] all = targets;
            for (int i = 0; i < all.Length; i++)
                if (all[i] is UIParticleEmitter e && e != null) yield return e;
        }

        private static SerializedProperty Rel(SerializedProperty parent, string name) => parent?.FindPropertyRelative(name);

        private static void Prop(SerializedProperty p, string label, string tooltip = null)
        {
            if (p != null) EditorGUILayout.PropertyField(p, new GUIContent(label, tooltip), true);
        }

        private static void Field(SerializedProperty parent, string name, string label = null, string tooltip = null)
        {
            SerializedProperty p = Rel(parent, name);
            if (p == null) return;
            if (label == null) EditorGUILayout.PropertyField(p, true);
            else EditorGUILayout.PropertyField(p, new GUIContent(label, tooltip), true);
        }

        private static bool Bool(SerializedProperty parent, string name)
        {
            SerializedProperty p = Rel(parent, name);
            return p != null && p.propertyType == SerializedPropertyType.Boolean && p.boolValue;
        }

        private static int EnumIndex(SerializedProperty parent, string name)
        {
            SerializedProperty p = Rel(parent, name);
            return p != null && p.propertyType == SerializedPropertyType.Enum ? p.enumValueIndex : -1;
        }

        private static void ClampInt(SerializedProperty parent, string name, int min)
        {
            SerializedProperty p = Rel(parent, name);
            if (p != null && p.propertyType == SerializedPropertyType.Integer && !p.hasMultipleDifferentValues && p.intValue < min) p.intValue = min;
        }

        private static void ClampFloat(SerializedProperty parent, string name, float min)
        {
            SerializedProperty p = Rel(parent, name);
            if (p != null && p.propertyType == SerializedPropertyType.Float && !p.hasMultipleDifferentValues && p.floatValue < min) p.floatValue = min;
        }
    }

    // =========================================================================================================
    // Edit Mode preview
    // =========================================================================================================

    /// <summary>
    /// Drives <see cref="UIParticleEmitter.EditorTick"/> for emitters shown in an inspector, in Edit Mode only.
    /// Preview state is runtime-only (never serialized); emitters are stopped and cleared when deselected, when the
    /// preview is turned off, before entering Play Mode and before assembly reloads.
    /// </summary>
    internal static class UIParticleEditorPreview
    {
        private const string PrefKey = "GameCore.UIParticle.PreviewInEditMode";
        private const double RestartDelay = 0.15;
        private const float AutoLoopDelay = 0.75f;
        private const float MaxDeltaTime = 0.1f;

        private sealed class Entry
        {
            public UIParticleEmitter Emitter;
            public int Refs;
            public bool Suspended;   // deselected (e.g. locked inspector); restarts when selected again
            public bool UserStopped; // Stop pressed: let particles die, no auto-loop
            public float DeadTime;
        }

        private static readonly List<Entry> s_Entries = new List<Entry>();
        private static bool s_Hooked;
        private static bool? s_Enabled;
        private static double s_LastTime;
        private static double s_RestartAt = -1;

        public static event Action RepaintRequested;

        public static bool Enabled
        {
            get => s_Enabled ??= EditorPrefs.GetBool(PrefKey, true);
            set
            {
                if (value == Enabled) return;
                s_Enabled = value;
                EditorPrefs.SetBool(PrefKey, value);
                if (Application.isPlaying) return;
                if (value) PlayAllEntries();
                else HaltAllEntries();
                SceneView.RepaintAll();
            }
        }

        // ----- Registration (inspector lifetime) ---------------------------------------------------------

        public static void Register(Object[] targets)
        {
            if (targets == null) return;
            foreach (Object t in targets)
            {
                if (!(t is UIParticleEmitter e) || e == null) continue;
                Entry entry = Find(e);
                if (entry != null)
                {
                    entry.Refs++;
                    continue;
                }
                s_Entries.Add(new Entry { Emitter = e, Refs = 1 });
                if (!Application.isPlaying && Enabled && CanPreview(e)) e.Play(true);
            }
            if (s_Entries.Count > 0) Hook();
        }

        public static void Unregister(Object[] targets)
        {
            if (targets == null) return;
            for (int i = s_Entries.Count - 1; i >= 0; i--)
            {
                Entry entry = s_Entries[i];
                if (entry.Emitter != null && !Contains(targets, entry.Emitter)) continue;
                if (--entry.Refs > 0 && entry.Emitter != null) continue;
                if (!Application.isPlaying) Halt(entry.Emitter);
                s_Entries.RemoveAt(i);
            }
            if (s_Entries.Count == 0) Unhook();
        }

        // ----- Playback commands (work in Edit Mode and Play Mode) ---------------------------------------

        public static void Play(Object[] targets)
        {
            if (!Application.isPlaying && !Enabled)
            {
                Enabled = true; // plays every registered emitter
                return;
            }
            ForEach(targets, (e, entry) =>
            {
                if (entry != null) entry.UserStopped = false;
                if (e.IsPaused) e.Resume();
                else e.Play(true);
            });
        }

        public static void Pause(Object[] targets) => ForEach(targets, (e, entry) => e.Pause());

        public static void Restart(Object[] targets)
        {
            if (!Application.isPlaying && !Enabled) Enabled = true;
            ForEach(targets, (e, entry) =>
            {
                if (entry != null) entry.UserStopped = false;
                e.Play(true);
            });
        }

        public static void Stop(Object[] targets) => ForEach(targets, (e, entry) =>
        {
            if (entry != null) entry.UserStopped = true;
            e.Stop(false);
        });

        /// <summary>Restarts previewed emitters shortly after the last change (debounced).</summary>
        public static void ScheduleRestart()
        {
            if (Application.isPlaying || s_Entries.Count == 0) return;
            s_RestartAt = EditorApplication.timeSinceStartup + RestartDelay;
        }

        // ----- Update loop -------------------------------------------------------------------------------

        private static void Hook()
        {
            if (s_Hooked) return;
            s_Hooked = true;
            s_LastTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += HaltAllEntries;
            Undo.undoRedoPerformed += ScheduleRestart;
            Undo.postprocessModifications += OnPostprocessModifications;
        }

        private static void Unhook()
        {
            if (!s_Hooked) return;
            s_Hooked = false;
            EditorApplication.update -= Update;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= HaltAllEntries;
            Undo.undoRedoPerformed -= ScheduleRestart;
            Undo.postprocessModifications -= OnPostprocessModifications;
        }

        private static void Update()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - s_LastTime), 0f, MaxDeltaTime);
            s_LastTime = now;
            if (Application.isPlaying)
            {
                RepaintRequested?.Invoke(); // keep the time / count readout live
                return;
            }
            if (!Enabled) return;

            bool restart = s_RestartAt > 0 && now >= s_RestartAt;
            if (restart) s_RestartAt = -1;

            bool any = false;
            for (int i = s_Entries.Count - 1; i >= 0; i--)
            {
                Entry entry = s_Entries[i];
                if (entry.Emitter == null)
                {
                    s_Entries.RemoveAt(i);
                    continue;
                }
                if (TickEntry(entry, dt, restart)) any = true;
            }

            if (!any) return;
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
            RepaintRequested?.Invoke();
        }

        private static bool TickEntry(Entry entry, float dt, bool restart)
        {
            UIParticleEmitter e = entry.Emitter;
            if (!CanPreview(e)) return false;

            if (!Selection.Contains(e.gameObject))
            {
                if (!entry.Suspended)
                {
                    Halt(e);
                    entry.Suspended = true;
                }
                return false;
            }

            if (entry.Suspended || (restart && !entry.UserStopped))
            {
                entry.Suspended = false;
                entry.UserStopped = false;
                entry.DeadTime = 0f;
                e.Play(true);
            }

            if (!e.IsPaused) e.EditorTick(dt);

            // Non-looping effects replay after a short pause so tweaks stay visible.
            if (!entry.UserStopped && !e.IsAlive)
            {
                entry.DeadTime += dt;
                if (entry.DeadTime >= AutoLoopDelay)
                {
                    entry.DeadTime = 0f;
                    e.Play(true);
                }
            }
            else
            {
                entry.DeadTime = 0f;
            }
            return true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) HaltAllEntries();
            else if (change == PlayModeStateChange.EnteredEditMode && Enabled) PlayAllEntries();
        }

        private static UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
        {
            for (int i = 0; i < modifications.Length; i++)
            {
                PropertyModification current = modifications[i].currentValue;
                if (current != null && current.target is UIParticleEmitter e && Find(e) != null)
                {
                    ScheduleRestart();
                    break;
                }
            }
            return modifications;
        }

        // ----- Helpers -----------------------------------------------------------------------------------

        private static bool CanPreview(UIParticleEmitter e) => e != null && e.isActiveAndEnabled && !EditorUtility.IsPersistent(e);

        private static void Halt(UIParticleEmitter e)
        {
            if (e == null) return;
            e.Stop(true);
            e.Clear();
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private static void PlayAllEntries()
        {
            foreach (Entry entry in s_Entries)
            {
                entry.UserStopped = false;
                entry.Suspended = false;
                entry.DeadTime = 0f;
                if (CanPreview(entry.Emitter)) entry.Emitter.Play(true);
            }
        }

        private static void HaltAllEntries()
        {
            foreach (Entry entry in s_Entries) Halt(entry.Emitter);
        }

        private static void ForEach(Object[] targets, Action<UIParticleEmitter, Entry> action)
        {
            if (targets == null) return;
            foreach (Object t in targets)
            {
                if (!(t is UIParticleEmitter e) || e == null) continue;
                if (!Application.isPlaying && !CanPreview(e)) continue;
                action(e, Find(e));
            }
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private static Entry Find(UIParticleEmitter e)
        {
            for (int i = 0; i < s_Entries.Count; i++)
                if (ReferenceEquals(s_Entries[i].Emitter, e)) return s_Entries[i];
            return null;
        }

        private static bool Contains(Object[] targets, Object o)
        {
            for (int i = 0; i < targets.Length; i++)
                if (ReferenceEquals(targets[i], o)) return true;
            return false;
        }
    }

    // =========================================================================================================
    // Shared editor helpers (inspector + menu)
    // =========================================================================================================

    internal static class UIParticleEditorUtility
    {
        private const string KnobPath = "UI/Skin/Knob.psd";
        private const string RectPath = "UI/Skin/UISprite.psd";

        /// <summary>Built-in sprite that suits a preset (null when the preset looks fine as plain quads).</summary>
        public static Sprite DefaultSpriteFor(UIParticlePresets.Preset preset)
        {
            switch (preset)
            {
                case UIParticlePresets.Preset.Default:
                    return null;
                case UIParticlePresets.Preset.Confetti:
                case UIParticlePresets.Preset.ConfettiBurst:
                    return AssetDatabase.GetBuiltinExtraResource<Sprite>(RectPath);
                default:
                    return AssetDatabase.GetBuiltinExtraResource<Sprite>(KnobPath);
            }
        }

        /// <summary>
        /// Applies a preset; records Undo when <paramref name="undoName"/> is given (pass null for objects created in the
        /// same undo group). Assigns a built-in sprite when the emitter has no source yet.
        /// </summary>
        public static void ApplyPreset(UIParticleEmitter e, UIParticlePresets.Preset preset, string undoName)
        {
            if (e == null) return;
            if (!string.IsNullOrEmpty(undoName)) Undo.RecordObject(e, undoName);
            UIParticlePresets.Apply(e, preset);
            if (e.Sprite == null && e.Texture == null)
            {
                Sprite sprite = DefaultSpriteFor(preset);
                if (sprite != null) e.Sprite = sprite;
            }
            e.SetAllDirty();
            PrefabUtility.RecordPrefabInstancePropertyModifications(e);
            EditorUtility.SetDirty(e);
        }
    }
}
