using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.VFX;

/// <summary>Inspector for KartVfxSwitch: only shows what the chosen mode uses, plus setup hints.</summary>
[CustomEditor(typeof(KartVfxSwitch))]
public class KartVfxSwitchEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var vfxSwitch = (KartVfxSwitch)target;
        var effect = vfxSwitch.GetComponent<VisualEffect>();
        VisualEffectAsset asset = effect != null ? effect.visualEffectAsset : null;

        if (asset == null)
            EditorGUILayout.HelpBox("Assign a graph to the Visual Effect component above.", MessageType.Info);
        if (!IsUnderKart(vfxSwitch))
            EditorGUILayout.HelpBox("Put this under the kart's KartModel. Without a KartMotor in a parent it does nothing.", MessageType.Info);

        SerializedProperty mode = serializedObject.FindProperty("mode");
        EditorGUILayout.PropertyField(mode);

        if (mode.enumValueIndex == (int)KartVfxSwitch.SwitchMode.WholeEffect)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("playWhen"), true);
            EditorGUILayout.HelpBox("Plays the whole effect while the condition is true, stops it otherwise. " +
                                    "Particles that are alive finish their lifetime.", MessageType.None);
        }
        else
        {
            if (asset != null && !HasExposed(asset, typeof(bool)) && !HasExposed(asset, typeof(float)))
                EditorGUILayout.HelpBox("This graph has no exposed Bool or Float. Add one in the graph's Blackboard " +
                                        "(tick Exposed), or use Whole Effect mode.", MessageType.Warning);

            EditorGUILayout.PropertyField(serializedObject.FindProperty("bools"), new GUIContent("Bool Properties"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("floats"), new GUIContent("Float Properties"), true);
        }

        serializedObject.ApplyModifiedProperties();
    }

    static bool IsUnderKart(Component component)
    {
        // In prefab mode the kart root may be the prefab root itself.
        return component.GetComponentInParent<KartMotor>(true) != null;
    }

    static bool HasExposed(VisualEffectAsset asset, System.Type type)
    {
        foreach (string _ in VfxPropertyNameDrawer.ExposedNames(asset, type)) return true;
        return false;
    }

    /// <summary>Right-click a GameObject in the Hierarchy (e.g. KartModel) > Kart > Kart Effect.</summary>
    [MenuItem("GameObject/Kart/Kart Effect", false, 10)]
    static void CreateKartEffect(MenuCommand command)
    {
        var go = new GameObject("FX_NewEffect");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        go.AddComponent<VisualEffect>();
        go.AddComponent<KartVfxSwitch>();
        Undo.RegisterCreatedObjectUndo(go, "Create Kart Effect");
        Selection.activeGameObject = go;
    }
}

/// <summary>Draws a string marked [VfxPropertyName] as a dropdown of the sibling Visual Effect's exposed properties.</summary>
[CustomPropertyDrawer(typeof(VfxPropertyNameAttribute))]
public class VfxPropertyNameDrawer : PropertyDrawer
{
    const string Missing = " (not in graph!)";

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var component = property.serializedObject.targetObject as Component;
        var effect = component != null ? component.GetComponent<VisualEffect>() : null;
        var type = ((VfxPropertyNameAttribute)attribute).PropertyType;

        if (property.propertyType != SerializedPropertyType.String || effect == null || effect.visualEffectAsset == null)
        {
            EditorGUI.PropertyField(position, property, label);
            return;
        }

        var names = new List<string>(ExposedNames(effect.visualEffectAsset, type));
        string current = property.stringValue;
        int index = names.IndexOf(current);

        var options = new List<string>(names);
        if (string.IsNullOrEmpty(current))
        {
            options.Insert(0, names.Count == 0 ? $"(no exposed {type.Name} in graph)" : "(pick a property)");
            index = 0;
        }
        else if (index < 0)
        {
            options.Insert(0, current + Missing);
            index = 0;
        }

        bool broken = !string.IsNullOrEmpty(current) && index == 0 && options[0].EndsWith(Missing);
        Color oldColor = GUI.color;
        if (broken) GUI.color = new Color(1f, 0.6f, 0.4f);

        EditorGUI.BeginProperty(position, label, property);
        int picked = EditorGUI.Popup(position, label.text, index, options.ToArray());
        EditorGUI.EndProperty();
        GUI.color = oldColor;

        if (picked != index)
        {
            string chosen = options[picked];
            if (names.Contains(chosen)) property.stringValue = chosen;
        }
    }

    public static IEnumerable<string> ExposedNames(VisualEffectAsset asset, System.Type type)
    {
        var exposed = new List<VFXExposedProperty>();
        asset.GetExposedProperties(exposed);
        foreach (VFXExposedProperty p in exposed)
        {
            if (p.type == type) yield return p.name;
        }
    }
}
