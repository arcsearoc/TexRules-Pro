using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TexRulesPro
{
    public static class TextureImporterHelper
    {
        public static bool ApplyProperties(SerializedObject so, IEnumerable<StringKV> properties)
        {
            if (so == null || properties == null)
                return false;

            var generalProps = new List<StringKV>();
            var platformProps = new Dictionary<string, List<StringKV>>();

            foreach (var prop in properties)
            {
                if (string.IsNullOrEmpty(prop.key))
                    continue;

                var (baseKey, platform) = SplitPlatformSuffix(prop.key);
                
                if (string.IsNullOrEmpty(platform))
                {
                    generalProps.Add(new StringKV { key = baseKey, value = prop.value });
                }
                else
                {
                    if (!platformProps.TryGetValue(platform, out var platformPropList))
                    {
                        platformPropList = new List<StringKV>();
                        platformProps[platform] = platformPropList;
                    }
                    
                    platformPropList.Add(new StringKV { key = baseKey, value = prop.value });
                }
            }

            bool changed = false;

            if (generalProps.Count > 0)
            {
                changed |= SerializedPropertyHelper.ApplyProperties(so, generalProps);
            }

            foreach (var platformEntry in platformProps)
            {
                string platform = platformEntry.Key;
                var platformPropList = platformEntry.Value;

                if (platformPropList.Count > 0)
                {
                    changed |= ApplyPlatformProperties(so, platform, platformPropList);
                }
            }
            return changed;
        }

        private static bool ApplyPlatformProperties(SerializedObject so, string platform, IEnumerable<StringKV> properties)
        {
            string unityPlatform = TextureImportApplier.ToUnityPlatformName(platform);

            var platformSettingsArray = so.FindProperty("m_PlatformSettings");
            if (platformSettingsArray == null || !platformSettingsArray.isArray)
            {
                Debug.LogWarning($"TextureImporterHelper: 无法找到平台设置数组");
                return false;
            }

            SerializedProperty platformSetting = null;
            for (int i = 0; i < platformSettingsArray.arraySize; i++)
            {
                var setting = platformSettingsArray.GetArrayElementAtIndex(i);
                var buildTarget = setting.FindPropertyRelative("m_BuildTarget");
                if (buildTarget != null && buildTarget.stringValue == unityPlatform)
                {
                    platformSetting = setting;
                    break;
                }
            }

            if (platformSetting == null)
            {
                platformSettingsArray.arraySize++;
                platformSetting = platformSettingsArray.GetArrayElementAtIndex(platformSettingsArray.arraySize - 1);
                platformSetting.FindPropertyRelative("m_BuildTarget").stringValue = unityPlatform;
            }

            bool changed = false;
            foreach (var prop in properties)
            {
                var propName = prop.key;
                if (string.IsNullOrEmpty(propName))
                    continue;

                var serializedProp = platformSetting.FindPropertyRelative(propName);
                if (serializedProp == null)
                {
                    Debug.LogWarning($"TextureImporterHelper: 未找到平台属性 '{propName}' for platform '{platform}'");
                    continue;
                }

                if (SerializedPropertyHelper.SetPropertyValue(serializedProp, prop.value))
                {
                    changed = true;
                }
            }

            if (changed)
            {
                var overriddenProp = platformSetting.FindPropertyRelative("m_Overridden");
                if (overriddenProp != null && !overriddenProp.boolValue)
                {
                    overriddenProp.boolValue = true;
                }
            }

            return changed;
        }


        public static (string baseKey, string platform) SplitPlatformSuffix(string key)
        {
            var idx = key.LastIndexOf('@');
            if (idx > 0 && idx < key.Length - 1)
            {
                return (key.Substring(0, idx), key.Substring(idx + 1));
            }
            return (key, string.Empty);
        }

        public static void PrintAllProperties(TextureImporter importer)
        {
            if (importer == null)
                return;

            var so = new SerializedObject(importer);
            SerializedPropertyHelper.PrintAllProperties(so);
            
            var platformSettingsArray = so.FindProperty("m_PlatformSettings");
            if (platformSettingsArray != null && platformSettingsArray.isArray)
            {
                for (int i = 0; i < platformSettingsArray.arraySize; i++)
                {
                    var platformSetting = platformSettingsArray.GetArrayElementAtIndex(i);
                    var buildTarget = platformSetting.FindPropertyRelative("m_BuildTarget");
                    if (buildTarget != null)
                    {
                        Debug.Log($"Platform: {buildTarget.stringValue}");
                        
                        var iterator = platformSetting.Copy();
                        var endProperty = platformSetting.GetEndProperty();
                        bool enterChildren = true;
                        
                        while (iterator.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iterator, endProperty))
                        {
                            enterChildren = false;
                            string value = SerializedPropertyHelper.GetPropertyValueAsString(iterator);
                            Debug.Log($"  Property: {iterator.propertyPath}, Type: {iterator.propertyType}, Value: {value}");
                        }
                    }
                }
            }
        }
    }
}