using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GameArch.Editor
{
    public static class UtilityUIElement
    {
        public static Button CreateButton(string text, Action onClick = null)
            => new(onClick) { text = text };

        public static Foldout CreateFoldout(string title, bool collapsed = false, EventCallback<ChangeEvent<bool>> onValueChanged = null)
        {
            var foldout = new Foldout { text = title, value = !collapsed };
            if (onValueChanged != null) foldout.RegisterValueChangedCallback(onValueChanged);
            return foldout;
        }

        public static TextField CreateTextField(string value = null, string label = null, EventCallback<ChangeEvent<string>> onValueChanged = null)
        {
            var field = new TextField { value = value ?? string.Empty, label = label };
            if (onValueChanged != null) field.RegisterValueChangedCallback(onValueChanged);
            return field;
        }

        public static IntegerField CreateIntegerField(int value, string label = null, EventCallback<ChangeEvent<int>> onValueChanged = null)
        {
            var field = new IntegerField { value = value, label = label };
            if (onValueChanged != null) field.RegisterValueChangedCallback(onValueChanged);
            return field;
        }

        public static FloatField CreateFloatField(float value, string label = null, EventCallback<ChangeEvent<float>> onValueChanged = null)
        {
            var field = new FloatField { value = value, label = label };
            if (onValueChanged != null) field.RegisterValueChangedCallback(onValueChanged);
            return field;
        }

        public static Toggle CreateToggle(bool value, string label = null, EventCallback<ChangeEvent<bool>> onValueChanged = null)
        {
            var toggle = new Toggle { value = value, label = label };
            if (onValueChanged != null) toggle.RegisterValueChangedCallback(onValueChanged);
            return toggle;
        }

        public static EnumField CreateEnumField(Enum value, string label = null, EventCallback<ChangeEvent<Enum>> onValueChanged = null)
        {
            var field = new EnumField(label, value);
            if (onValueChanged != null) field.RegisterValueChangedCallback(onValueChanged);
            return field;
        }

        public static DropdownField CreateDropdownField(string label, List<string> choices, int defaultIndex = 0, EventCallback<ChangeEvent<string>> onValueChanged = null)
        {
            var dropdown = new DropdownField(label, choices, defaultIndex);
            if (onValueChanged != null) dropdown.RegisterValueChangedCallback(onValueChanged);
            return dropdown;
        }

        public static ObjectField CreateObjectField<T>(T value, string label, EventCallback<ChangeEvent<Object>> onValueChanged = null) where T : Object
        {
            var field = new ObjectField(label)
            {
                value = value,
                objectType = typeof(T),
                allowSceneObjects = false
            };
            if (onValueChanged != null) field.RegisterValueChangedCallback(onValueChanged);
            return field;
        }

        public static PropertyField CreatePropertyField(Object obj, string label, string propertyName, EventCallback<SerializedPropertyChangeEvent> onValueChanged = null)
        {
            var serializedObject = new SerializedObject(obj);
            var prop = serializedObject.FindProperty(propertyName);
            if (prop == null)
            {
                Debug.LogError($"[UtilityUIElement] Property '{propertyName}' not found on {obj.name}.");
                return null;
            }

            var field = new PropertyField(prop, label);
            field.BindProperty(prop);
            if (onValueChanged != null) field.RegisterValueChangeCallback(onValueChanged);
            return field;
        }

        public static Label CreateLabel(string text = "")
            => new(text);
    }
}
