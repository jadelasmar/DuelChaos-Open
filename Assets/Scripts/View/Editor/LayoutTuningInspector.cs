using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // The Inspector of LayoutTuning: every group folds, has a Reset button, shows the value the layout really used (when it had to shrink it) read-only beside
    // the field, and warns (never blocks) when a text size is under 18 units or a tap target under 48.
    [CustomEditor(typeof(LayoutTuning))]
    public sealed class LayoutTuningInspector : UnityEditor.Editor
    {
        private const float MinText = 18, MinTap = 48;   // (UiTheme.MinTextSize and the 48-unit tap minimum)

        [MenuItem("DuelChaos/Layout Tuning")]
        public static void Select()
        {
            var asset = Resources.Load<LayoutTuning>(LayoutTuning.ResourceName);
            if (asset == null)
            {
                System.IO.Directory.CreateDirectory("Assets/Resources");
                asset = CreateInstance<LayoutTuning>();
                AssetDatabase.CreateAsset(asset, "Assets/Resources/" + LayoutTuning.ResourceName + ".asset");
                AssetDatabase.SaveAssets();
            }
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            if (Application.isPlaying) EditorGUILayout.HelpBox("Play mode: a change rebuilds the open screen as soon as it is idle.", MessageType.Info);
            foreach (var groupField in typeof(LayoutTuning).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var property = serializedObject.FindProperty(groupField.Name);
                if (property == null || property.propertyType != SerializedPropertyType.Generic) continue;
                DrawGroup(groupField, property);
            }
            serializedObject.ApplyModifiedProperties();
            if (Application.isPlaying) Repaint();   // (the effective values change while the layout is rebuilt)
        }

        private void DrawGroup(FieldInfo groupField, SerializedProperty group)
        {
            var header = groupField.GetCustomAttribute<HeaderAttribute>();
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            group.isExpanded = EditorGUILayout.Foldout(group.isExpanded, header != null ? header.header : ObjectNames.NicifyVariableName(groupField.Name), true);
            if (GUILayout.Button("Reset", GUILayout.Width(60)))
            {
                Undo.RecordObject(target, "Reset " + groupField.Name);
                groupField.SetValue(target, Activator.CreateInstance(groupField.FieldType));
                EditorUtility.SetDirty(target);
                serializedObject.Update();
            }
            EditorGUILayout.EndHorizontal();
            if (group.isExpanded)
            {
                var value = groupField.GetValue(target);
                var end = group.GetEndProperty();
                var child = group.Copy();
                bool enter = true;
                while (child.NextVisible(enter) && !SerializedProperty.EqualContents(child, end))
                {
                    enter = false;
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PropertyField(child, true);
                    DrawEffective(groupField.Name + "." + child.name, child);
                    EditorGUILayout.EndHorizontal();
                }
                foreach (var field in groupField.FieldType.GetFields(BindingFlags.Public | BindingFlags.Instance)) Warn(field, value);
            }
            EditorGUILayout.EndVertical();
        }

        // Beside a field: what the layout used instead, when it is not the value set.
        private static void DrawEffective(string key, SerializedProperty property)
        {
            if (!Application.isPlaying || property.propertyType != SerializedPropertyType.Float) return;
            if (!LayoutTuning.Effective.TryGetValue(key, out float used) || Mathf.Abs(used - property.floatValue) < 0.01f) return;
            using (new EditorGUI.DisabledScope(true)) EditorGUILayout.FloatField("in use", used, GUILayout.Width(150));
        }

        private static void Warn(FieldInfo field, object group)
        {
            float number;
            if (field.FieldType == typeof(float)) number = (float)field.GetValue(group);
            else if (field.FieldType == typeof(int)) number = (int)field.GetValue(group);
            else return;
            if (field.GetCustomAttribute<TextSizeAttribute>() != null && number < MinText)
                EditorGUILayout.HelpBox($"{ObjectNames.NicifyVariableName(field.Name)} is {number}: text under {MinText} units is hard to read on a phone.", MessageType.Warning);
            if (field.GetCustomAttribute<TapSizeAttribute>() != null && number < MinTap)
                EditorGUILayout.HelpBox($"{ObjectNames.NicifyVariableName(field.Name)} is {number}: a tap target under {MinTap} units is hard to hit.", MessageType.Warning);
        }
    }
}
