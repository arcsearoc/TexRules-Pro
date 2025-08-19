using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TexRulesPro
{
    /// <summary>
    /// 通用的 SerializedObject 属性修改工具类
    /// </summary>
    public static class SerializedPropertyHelper
    {
        /// <summary>
        /// 使用 StringKV 列表修改 SerializedObject 的属性
        /// </summary>
        /// <param name="so">要修改的 SerializedObject</param>
        /// <param name="properties">属性键值对列表</param>
        /// <returns>是否有属性被修改</returns>
        public static bool ApplyProperties(SerializedObject so, IEnumerable<StringKV> properties)
        {
            if (so == null || properties == null)
                return false;

            so.Update();
            bool changed = false;

            foreach (var prop in properties)
            {
                if (string.IsNullOrEmpty(prop.key))
                    continue;

                var serializedProp = so.FindProperty(prop.key);
                if (serializedProp == null)
                {
                    Debug.LogWarning($"SerializedPropertyHelper: 未找到属性 '{prop.key}'");
                    continue;
                }

                if (SetPropertyValue(serializedProp, prop.value))
                {
                    changed = true;
                }
            }

            if (changed)
            {
                so.ApplyModifiedProperties();
            }

            return changed;
        }

        /// <summary>
        /// 设置单个 SerializedProperty 的值
        /// </summary>
        /// <param name="property">要设置的属性</param>
        /// <param name="value">要设置的值（字符串形式）</param>
        /// <returns>是否成功设置值且值发生了变化</returns>
        public static bool SetPropertyValue(SerializedProperty property, string value)
        {
            if (property == null || value == null)
                return false;

            try
            {
                switch (property.propertyType)
                {
                    case SerializedPropertyType.Integer:
                        if (int.TryParse(value, out int intValue))
                        {
                            // 只有在值不同时才设置
                            if (property.intValue != intValue)
                            {
                                property.intValue = intValue;
                                return true;
                            }
                        }
                        break;

                    case SerializedPropertyType.Boolean:
                        bool newBoolValue = false;
                        bool parsed = false;
                        
                        if (bool.TryParse(value, out bool boolValue))
                        {
                            newBoolValue = boolValue;
                            parsed = true;
                        }
                        else if (value == "0")
                        {
                            newBoolValue = false;
                            parsed = true;
                        }
                        else if (value == "1")
                        {
                            newBoolValue = true;
                            parsed = true;
                        }
                        
                        if (parsed && property.boolValue != newBoolValue)
                        {
                            property.boolValue = newBoolValue;
                            return true;
                        }
                        break;

                    case SerializedPropertyType.Float:
                        if (float.TryParse(value, out float floatValue))
                        {
                            // 浮点数比较使用一个小的误差范围
                            if (Math.Abs(property.floatValue - floatValue) > 0.0001f)
                            {
                                property.floatValue = floatValue;
                                return true;
                            }
                        }
                        break;

                    case SerializedPropertyType.String:
                        if (property.stringValue != value)
                        {
                            property.stringValue = value;
                            return true;
                        }
                        break;

                    case SerializedPropertyType.Enum:
                        if (int.TryParse(value, out int enumValue))
                        {
                            if (property.enumValueIndex != enumValue)
                            {
                                property.enumValueIndex = enumValue;
                                return true;
                            }
                        }
                        else
                        {
                            // 尝试通过名称匹配枚举值
                            string[] enumNames = property.enumNames;
                            for (int i = 0; i < enumNames.Length; i++)
                            {
                                if (string.Equals(enumNames[i], value, StringComparison.OrdinalIgnoreCase) && 
                                    property.enumValueIndex != i)
                                {
                                    property.enumValueIndex = i;
                                    return true;
                                }
                            }
                        }
                        break;

                    case SerializedPropertyType.Vector2:
                        try
                        {
                            string[] parts = value.Split(',');
                            if (parts.Length == 2 &&
                                float.TryParse(parts[0], out float x) &&
                                float.TryParse(parts[1], out float y))
                            {
                                Vector2 newValue = new Vector2(x, y);
                                if (property.vector2Value != newValue)
                                {
                                    property.vector2Value = newValue;
                                    return true;
                                }
                            }
                        }
                        catch { }
                        break;

                    case SerializedPropertyType.Vector3:
                        try
                        {
                            string[] parts = value.Split(',');
                            if (parts.Length == 3 &&
                                float.TryParse(parts[0], out float x) &&
                                float.TryParse(parts[1], out float y) &&
                                float.TryParse(parts[2], out float z))
                            {
                                Vector3 newValue = new Vector3(x, y, z);
                                if (property.vector3Value != newValue)
                                {
                                    property.vector3Value = newValue;
                                    return true;
                                }
                            }
                        }
                        catch { }
                        break;

                    case SerializedPropertyType.Vector4:
                        try
                        {
                            string[] parts = value.Split(',');
                            if (parts.Length == 4 &&
                                float.TryParse(parts[0], out float x) &&
                                float.TryParse(parts[1], out float y) &&
                                float.TryParse(parts[2], out float z) &&
                                float.TryParse(parts[3], out float w))
                            {
                                Vector4 newValue = new Vector4(x, y, z, w);
                                if (property.vector4Value != newValue)
                                {
                                    property.vector4Value = newValue;
                                    return true;
                                }
                            }
                        }
                        catch { }
                        break;

                    case SerializedPropertyType.Color:
                        try
                        {
                            string[] parts = value.Split(',');
                            if (parts.Length >= 3 &&
                                float.TryParse(parts[0], out float r) &&
                                float.TryParse(parts[1], out float g) &&
                                float.TryParse(parts[2], out float b))
                            {
                                float a = 1.0f;
                                if (parts.Length >= 4 && float.TryParse(parts[3], out float alpha))
                                {
                                    a = alpha;
                                }
                                
                                Color newValue = new Color(r, g, b, a);
                                if (property.colorValue != newValue)
                                {
                                    property.colorValue = newValue;
                                    return true;
                                }
                            }
                        }
                        catch { }
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"SerializedPropertyHelper: 设置属性 '{property.propertyPath}' 值 '{value}' 时出错: {e.Message}");
            }

            return false;
        }

        /// <summary>
        /// 获取 SerializedProperty 的值（字符串形式）
        /// </summary>
        /// <param name="property">要获取值的属性</param>
        /// <returns>属性值的字符串表示</returns>
        public static string GetPropertyValueAsString(SerializedProperty property)
        {
            if (property == null)
                return string.Empty;

            try
            {
                switch (property.propertyType)
                {
                    case SerializedPropertyType.Integer:
                        return property.intValue.ToString();

                    case SerializedPropertyType.Boolean:
                        return property.boolValue.ToString().ToLowerInvariant();

                    case SerializedPropertyType.Float:
                        return property.floatValue.ToString();

                    case SerializedPropertyType.String:
                        return property.stringValue;

                    case SerializedPropertyType.Enum:
                        if (property.enumValueIndex >= 0 && property.enumValueIndex < property.enumNames.Length)
                        {
                            return property.enumNames[property.enumValueIndex];
                        }
                        return property.enumValueIndex.ToString();

                    case SerializedPropertyType.Vector2:
                        var v2 = property.vector2Value;
                        return $"{v2.x},{v2.y}";

                    case SerializedPropertyType.Vector3:
                        var v3 = property.vector3Value;
                        return $"{v3.x},{v3.y},{v3.z}";

                    case SerializedPropertyType.Vector4:
                        var v4 = property.vector4Value;
                        return $"{v4.x},{v4.y},{v4.z},{v4.w}";

                    case SerializedPropertyType.Color:
                        var c = property.colorValue;
                        return $"{c.r},{c.g},{c.b},{c.a}";

                    case SerializedPropertyType.ObjectReference:
                        return property.objectReferenceValue != null ? property.objectReferenceValue.name : "null";

                    case SerializedPropertyType.Generic:
                        return "Generic";

                    default:
                        return property.propertyType.ToString();
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"SerializedPropertyHelper: 获取属性 '{property.propertyPath}' 值时出错: {e.Message}");
                return string.Empty;
            }
        }

        /// <summary>
        /// 打印 SerializedObject 的所有属性
        /// </summary>
        /// <param name="so">要打印属性的 SerializedObject</param>
        /// <param name="includeChildren">是否包含子属性</param>
        public static void PrintAllProperties(SerializedObject so, bool includeChildren = true)
        {
            if (so == null)
                return;

            var iterator = so.GetIterator();
            bool enterChildren = includeChildren;

            Debug.Log($"SerializedObject 属性列表 ({so.targetObject.name}):");
            while (iterator.NextVisible(enterChildren))
            {
                string value = GetPropertyValueAsString(iterator);
                Debug.Log($"Property: {iterator.propertyPath}, Type: {iterator.propertyType}, Value: {value}");
            }
        }
    }
}