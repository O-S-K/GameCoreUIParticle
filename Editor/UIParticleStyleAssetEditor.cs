using UnityEditor;
using UnityEngine;

namespace GameCore.UIParticles.Editor
{
    /// <summary>Inspector for a saved style: apply it to the selected emitters, or refresh it from the selected emitter.</summary>
    [CustomEditor(typeof(UIParticleStyleAsset))]
    public sealed class UIParticleStyleAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var style = (UIParticleStyleAsset)target;
            UIParticleEmitter[] selected = Selection.GetFiltered<UIParticleEmitter>(SelectionMode.Editable | SelectionMode.ExcludePrefab);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Use from code:  fx.Fly(thisStyle, from, to, count)  or  thisStyle.ApplyTo(emitter)", EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(selected.Length == 0))
                    {
                        if (GUILayout.Button(new GUIContent("Apply to Selected Emitters", "Lock this inspector, select emitters in the Hierarchy, then click.")))
                        {
                            foreach (UIParticleEmitter e in selected)
                            {
                                Undo.RecordObject(e, "Apply UI Particle Style");
                                style.ApplyTo(e);
                                EditorUtility.SetDirty(e);
                            }
                        }
                        if (GUILayout.Button(new GUIContent("Capture from Selected", "Overwrite this style with the first selected emitter's settings.")))
                        {
                            Undo.RecordObject(style, "Capture UI Particle Style");
                            style.CaptureFrom(selected[0]);
                            EditorUtility.SetDirty(style);
                        }
                    }
                }
                if (selected.Length == 0)
                    EditorGUILayout.LabelField("Lock this inspector (padlock) and select emitters in the Hierarchy to apply or capture.", EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.Space(4f);
            DrawDefaultInspector();
        }
    }
}
