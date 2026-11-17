using Pioneer.Objects;
using UnityEditor;
using UnityEngine;

// Inspector에서 Left, Right 등을 동시에 선택하고 Variant override도 유지한다.
[CustomPropertyDrawer(typeof(Trigger.Sides))]
public class TriggerSidesDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        bool previousMixed = EditorGUI.showMixedValue;
        EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
        EditorGUI.BeginChangeCheck();
        var selected = (Trigger.Sides)EditorGUI.EnumFlagsField(position, label,
            (Trigger.Sides)property.intValue);
        if (EditorGUI.EndChangeCheck()) property.intValue = (int)(selected & Trigger.Sides.All);
        EditorGUI.showMixedValue = previousMixed;
        EditorGUI.EndProperty();
    }
}
