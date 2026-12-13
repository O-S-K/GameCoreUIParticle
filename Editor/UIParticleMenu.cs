using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameCore.UIParticles.Editor
{
    /// <summary>GameObject > UI > GameCore Particle > (preset) creation menu.</summary>
    internal static class UIParticleMenu
    {
#if UNITY_6000_0_OR_NEWER
        // Unity 6 renamed the uGUI submenu to "UI (Canvas)"; "GameObject/UI" would create a second, separate submenu.
        private const string Root = "GameObject/UI (Canvas)/GameCore Particle/";
#else
        private const string Root = "GameObject/UI/GameCore Particle/";
#endif
        private const int Priority = 2100; // just after Unity's own GameObject/UI items

        [MenuItem(Root + "Default", false, Priority + 0)]
        private static void CreateDefault(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.Default);

        [MenuItem(Root + "Coin Collect", false, Priority + 1)]
        private static void CreateCoinCollect(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.CoinCollect);

        [MenuItem(Root + "Confetti", false, Priority + 2)]
        private static void CreateConfetti(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.Confetti);

        [MenuItem(Root + "Confetti Burst", false, Priority + 3)]
        private static void CreateConfettiBurst(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.ConfettiBurst);

        [MenuItem(Root + "Sparkle", false, Priority + 4)]
        private static void CreateSparkle(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.Sparkle);

        [MenuItem(Root + "Explosion", false, Priority + 5)]
        private static void CreateExplosion(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.Explosion);

        [MenuItem(Root + "Snow", false, Priority + 6)]
        private static void CreateSnow(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.Snow);

        [MenuItem(Root + "Magic Dust", false, Priority + 7)]
        private static void CreateMagicDust(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.MagicDust);

        [MenuItem(Root + "Ring Pulse", false, Priority + 8)]
        private static void CreateRingPulse(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.RingPulse);

        [MenuItem(Root + "Fireworks", false, Priority + 9)]
        private static void CreateFireworks(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.Fireworks);

        [MenuItem(Root + "Bubbles", false, Priority + 10)]
        private static void CreateBubbles(MenuCommand cmd) => Create(cmd, UIParticlePresets.Preset.Bubbles);

        // -------------------------------------------------------------------------------------------------

        private static void Create(MenuCommand cmd, UIParticlePresets.Preset preset)
        {
            // Unity invokes a GameObject menu item once per selected object when several are selected; only act once.
            if (cmd.context != null && Selection.objects.Length > 1 && cmd.context != Selection.activeGameObject) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create UI Particle");

            RectTransform parent = ResolveParent(cmd.context as GameObject ?? Selection.activeGameObject);
            UIParticleEmitter emitter = CreateEmitter(parent, preset);

            if (preset == UIParticlePresets.Preset.CoinCollect)
                emitter.Attractor.Target = CreateCoinTarget(parent);

            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = emitter.gameObject;
        }

        private static UIParticleEmitter CreateEmitter(RectTransform parent, UIParticlePresets.Preset preset)
        {
            string name = GameObjectUtility.GetUniqueNameForSibling(parent, "UI Particle - " + ObjectNames.NicifyVariableName(preset.ToString()));
            var go = new GameObject(name, typeof(RectTransform));
            GameObjectUtility.SetParentAndAlign(go, parent.gameObject);

            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(100f, 100f);
            rt.anchoredPosition = Vector2.zero;
            PlaceForPreset(rt, parent, preset);

            Undo.RegisterCreatedObjectUndo(go, "Create UI Particle");
            var emitter = go.AddComponent<UIParticleEmitter>();
            emitter.raycastTarget = false;
            UIParticleEditorUtility.ApplyPreset(emitter, preset, null);
            return emitter;
        }

        /// <summary>Screen-wide presets sit on the matching canvas edge when created directly under a Canvas.</summary>
        private static void PlaceForPreset(RectTransform rt, RectTransform parent, UIParticlePresets.Preset preset)
        {
            if (parent.GetComponent<Canvas>() == null) return;
            switch (preset)
            {
                case UIParticlePresets.Preset.Confetti:
                case UIParticlePresets.Preset.Snow:
                    SetAnchor(rt, new Vector2(0.5f, 1f), new Vector2(0f, 20f));
                    break;
                case UIParticlePresets.Preset.ConfettiBurst:
                case UIParticlePresets.Preset.Fireworks:
                case UIParticlePresets.Preset.Bubbles:
                    SetAnchor(rt, new Vector2(0.5f, 0f), new Vector2(0f, 100f));
                    break;
            }
        }

        private static void SetAnchor(RectTransform rt, Vector2 anchor, Vector2 position)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = position;
        }

        private static RectTransform CreateCoinTarget(RectTransform parent)
        {
            string name = GameObjectUtility.GetUniqueNameForSibling(parent, "Coin Target");
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            GameObjectUtility.SetParentAndAlign(go, parent.gameObject);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(96f, 96f);
            rt.anchoredPosition = new Vector2(-110f, -110f);

            var image = go.GetComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            image.color = new Color(1f, 0.82f, 0.2f, 1f);
            image.raycastTarget = false;

            Undo.RegisterCreatedObjectUndo(go, "Create Coin Target");
            return rt;
        }

        // -------------------------------------------------------------------------------------------------
        // Parent resolution: selected RectTransform > first Canvas > new Canvas
        // -------------------------------------------------------------------------------------------------

        private static RectTransform ResolveParent(GameObject selected)
        {
            if (selected != null && !EditorUtility.IsPersistent(selected))
            {
                var rt = selected.GetComponent<RectTransform>();
                if (rt != null && rt.GetComponentInParent<Canvas>(true) != null) return rt;
            }

            Canvas canvas = FindCanvas();
            if (canvas != null) return (RectTransform)canvas.transform;

            canvas = CreateCanvas();
            EnsureEventSystem();
            return (RectTransform)canvas.transform;
        }

        private static Canvas FindCanvas()
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null)
            {
                Canvas inStage = stage.prefabContentsRoot.GetComponentInChildren<Canvas>(true);
                if (inStage != null) return inStage.rootCanvas;
            }

            Canvas found = Object.FindFirstObjectByType<Canvas>();
            return found != null ? found.rootCanvas : null;
        }

        private static Canvas CreateCanvas()
        {
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) go.layer = uiLayer;

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null)
                GameObjectUtility.SetParentAndAlign(go, stage.prefabContentsRoot);

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;

            Undo.RegisterCreatedObjectUndo(go, "Create Canvas");
            return canvas;
        }

        private static void EnsureEventSystem()
        {
            if (PrefabStageUtility.GetCurrentPrefabStage() != null) return; // prefabs should not carry an EventSystem
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;

            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            System.Type inputSystemModule = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputSystemModule != null) go.AddComponent(inputSystemModule);
            else go.AddComponent<StandaloneInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
            Undo.RegisterCreatedObjectUndo(go, "Create EventSystem");
        }
    }
}
