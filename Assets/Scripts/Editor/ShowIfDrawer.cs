using System;
using SpartaGame.Core;
using UnityEditor;
using UnityEngine;

namespace SpartaGame.Editor
{
    /// <summary>
    /// ShowIfAttribute 조건에 따라 인스펙터 필드 노출 여부를 제어하는 PropertyDrawer.
    /// </summary>
    [CustomPropertyDrawer(typeof(ShowIfAttribute))]
    public sealed class ShowIfDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return ShouldShow(property)
                ? EditorGUI.GetPropertyHeight(property, label, true)
                : 0f;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (!ShouldShow(property))
                return;

            EditorGUI.PropertyField(position, property, label, true);
        }

        private bool ShouldShow(SerializedProperty property)
        {
            var attr = (ShowIfAttribute)attribute;
            if (string.IsNullOrEmpty(attr.ConditionField))
                return true;

            SerializedProperty conditionProp = FindSiblingProperty(property, attr.ConditionField);
            if (conditionProp == null)
                return true;

            switch (conditionProp.propertyType)
            {
                case SerializedPropertyType.Boolean:
                    bool expectedBool = attr.ExpectedValue is bool b ? b : Convert.ToBoolean(attr.ExpectedValue);
                    return conditionProp.boolValue == expectedBool;

                case SerializedPropertyType.Enum:
                    if (attr.ExpectedValue == null) return true;
                    int expectedEnum = Convert.ToInt32(attr.ExpectedValue);
                    return conditionProp.intValue == expectedEnum;

                case SerializedPropertyType.Integer:
                    if (attr.ExpectedValue == null) return true;
                    int expectedInt = Convert.ToInt32(attr.ExpectedValue);
                    return conditionProp.intValue == expectedInt;

                default:
                    return true;
            }
        }

        private static SerializedProperty FindSiblingProperty(SerializedProperty property, string siblingName)
        {
            string path = property.propertyPath;
            int lastDot = path.LastIndexOf('.');
            if (lastDot < 0)
                return property.serializedObject.FindProperty(siblingName);

            string parentPath = path.Substring(0, lastDot + 1) + siblingName;
            return property.serializedObject.FindProperty(parentPath);
        }
    }
}
