using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace TexRulesPro
{
    [Serializable]
    public class StringKV
    {
        public string key;
        public string value;
    }

    [Serializable]
    public class MatchCondition
    {
        public enum MatchType
        {
            PathStartsWith,
            PathContains,
            Regex,
            Folder,
            FileExtension,
            TextureProperty
        }

        public MatchType type = MatchType.PathContains;
        public string pattern = string.Empty;
        public bool not = false;

        public bool Evaluate(string assetPath, SerializedObject so)
        {
            if (string.IsNullOrEmpty(assetPath))
                return false;

            string p = NormalizePath(assetPath);
            bool result = false;

            switch (type)
            {
                case MatchType.PathStartsWith:
                    result = p.StartsWith(NormalizePath(pattern), StringComparison.OrdinalIgnoreCase);
                    break;
                case MatchType.PathContains:
                    result = p.IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0;
                    break;
                case MatchType.Regex:
                    try { result = Regex.IsMatch(p, pattern); } catch { result = false; }
                    break;
                case MatchType.Folder:
                    {
                        string folder = NormalizePath(pattern).TrimEnd('/');
                        if (!string.IsNullOrEmpty(folder))
                        {
                            result = p.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase) || string.Equals(p, folder, StringComparison.OrdinalIgnoreCase);
                        }
                        else { result = false; }
                    }
                    break;
                case MatchType.FileExtension:
                    {
                        string ext = Path.GetExtension(p)?.TrimStart('.').ToLowerInvariant();
                        if (string.IsNullOrEmpty(ext)) { result = false; break; }
                        var items = (pattern ?? string.Empty).Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => s.Trim().TrimStart('.').ToLowerInvariant());
                        result = items.Contains(ext);
                    }
                    break;
                case MatchType.TextureProperty:
                    {
                        if (so == null) { result = false; break; }
                        
                        string patternStr = pattern ?? string.Empty;
                        bool isNotEqual = patternStr.Contains("!=");
                        
                        string[] parts = isNotEqual 
                            ? patternStr.Split(new[] { "!=" }, StringSplitOptions.None) 
                            : patternStr.Split(new[] { "=" }, StringSplitOptions.None);
                            
                        if (parts.Length != 2) { result = false; break; }
                        
                        string propKey = parts[0].Trim();
                        string expectedValue = parts[1].Trim();
                        
                        string actualValue = GetTextureImporterPropertyValue(so, propKey);
                        
                        result = isNotEqual 
                            ? !string.Equals(actualValue, expectedValue, StringComparison.OrdinalIgnoreCase)
                            : string.Equals(actualValue, expectedValue, StringComparison.OrdinalIgnoreCase);
                    }
                    break;
            }

            return not ? !result : result;
        }
        
        private static readonly Dictionary<string, string> s_PropertyPathMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "textureType", "m_TextureType" },
            { "srgb", "m_sRGBTexture" },
            { "srgbtexture", "m_sRGBTexture" },
            { "alphaistransparency", "m_AlphaIsTransparency" },
            { "readable", "m_IsReadable" },
            { "isreadable", "m_IsReadable" },
            { "mipmapsenabled", "m_EnableMipMap" },
            { "wrapmode", "m_WrapMode" },
            { "filtermode", "m_FilterMode" },
            { "anisolevel", "m_Aniso" },
            { "npotscale", "m_NPOTScale" },
            { "crunchedcompression", "m_CrunchedCompression" },
            { "compressionquality", "m_CompressionQuality" },
            { "spritepixelsperunit", "m_SpritePixelsToUnits" }
        };

        private static string GetStringValueFromSerializedProperty(SerializedProperty prop)
        {
            if (prop == null) return string.Empty;
            switch (prop.propertyType)
            {
                case SerializedPropertyType.Integer: return prop.intValue.ToString();
                case SerializedPropertyType.Boolean: return prop.boolValue.ToString().ToLowerInvariant();
                case SerializedPropertyType.Float: return prop.floatValue.ToString();
                case SerializedPropertyType.String: return prop.stringValue;
                case SerializedPropertyType.Enum:
                    if (prop.enumValueIndex < 0 || prop.enumValueIndex >= prop.enumNames.Length)
                        return prop.intValue.ToString();
                    return prop.enumNames[prop.enumValueIndex];
                default:
                    return string.Empty;
            }
        }

        private string GetTextureImporterPropertyValue(SerializedObject so, string propertyName)
        {
            if (so == null || string.IsNullOrEmpty(propertyName))
                return string.Empty;

            var parts = propertyName.Split('@');
            if (parts.Length == 2)
            {
                var ti = so.targetObject as TextureImporter;
                if (ti == null) return string.Empty;

                string baseKey = parts[0].ToLowerInvariant();
                string platform = parts[1];
                
                string unityPlatform = TextureImportApplier.ToUnityPlatformName(platform);
                var settings = ti.GetPlatformTextureSettings(unityPlatform);
                
                switch (baseKey)
                {
                    case "maxtexturesize": return settings.maxTextureSize.ToString();
                    case "format": return settings.format.ToString();
                    case "compressionquality": return settings.compressionQuality.ToString();
                    case "allowsalphasplitting": return settings.allowsAlphaSplitting.ToString().ToLowerInvariant();
                    case "resizealgorithm":
                        #if UNITY_2021_2_OR_NEWER
                        return settings.resizeAlgorithm.ToString();
                        #else
                        return string.Empty;
                        #endif
                    default:
                        return string.Empty;
                }
            }
            
            if (s_PropertyPathMappings.TryGetValue(propertyName, out var propertyPath))
            {
                var prop = so.FindProperty(propertyPath);
                return GetStringValueFromSerializedProperty(prop);
            }

            return string.Empty;
        }

        private static string NormalizePath(string path)
        {
            return (path ?? "").Replace('\\', '/').Trim();
        }
    }

    [Serializable]
    public class TexRule
    {
        public string name = "New Rule";
        public bool enabled = true;
        public List<MatchCondition> conditions = new List<MatchCondition>();
        public List<StringKV> properties = new List<StringKV>();

        public bool Matches(string assetPath, SerializedObject so)
        {
            if (!enabled || conditions == null || conditions.Count == 0) return false;

            foreach (var cond in conditions)
            {
                if (cond == null) continue;
                if (!cond.Evaluate(assetPath, so)) return false;
            }

            return true;
        }
    }

    public class TexRulesConfig : ScriptableObject
    {
        public List<TexRule> rules = new List<TexRule>();
        public const string AssetPath = "Assets/TexRulesPro/Editor/Data/TexRulesConfig.asset";

        public static TexRulesConfig LoadOrCreate()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TexRulesConfig>(AssetPath);
            if (asset == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
                asset = CreateInstance<TexRulesConfig>();
                AssetDatabase.CreateAsset(asset, AssetPath);
                AssetDatabase.SaveAssets();
            }
            return asset;
        }

        public void Save()
        {
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
        }

        [Serializable]
        private class Wrapper { public List<TexRule> rules = new List<TexRule>(); }

        public void ExportToJson(string savePath)
        {
            var wrapper = new Wrapper { rules = this.rules };
            var json = JsonUtility.ToJson(wrapper, true);
            File.WriteAllText(savePath, json);
            AssetDatabase.Refresh();
        }

        public void ImportFromJson(string openPath)
        {
            var json = File.ReadAllText(openPath);
            var wrapper = JsonUtility.FromJson<Wrapper>(json);
            if (wrapper != null && wrapper.rules != null)
            {
                this.rules = wrapper.rules;
                Save();
            }
        }
    }

    public static class TextureImportApplier
    {
        public static string ToUnityPlatformName(string plat)
        {
            if (string.IsNullOrEmpty(plat)) plat = "Default";
            plat = plat.Trim();
            switch (plat.ToLowerInvariant())
            {
                case "default":
                case "Default":
                    return "DefaultTexturePlatform";
                case "android":
                case "Android":
                    return "Android";
                case "iphone":
                case "iPhone":
                case "IPhone":
                case "ios":
                case "iOS":
                case "IOS":
                    return "iOS";
                case "standalone":
                case "Standalone":
                case "StandAlone":
                case "pc":
                case "PC":
                    return "Standalone";
                case "webgl":
                case "webGL":
                case "WebGL":
                case "Webgl":
                    return "WebGL";
                default: return plat;
            }
        }

        public static int ApplyToSelectionMerged(TexRulesConfig config)
        {
            var assetPaths = GetSelectedTextureAssetPaths(true);
            return ApplyMergedToAssetPaths(config, assetPaths);
        }

        public static int ApplyAllTexturesMerged(TexRulesConfig config)
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D");
            var paths = guids.Select(AssetDatabase.GUIDToAssetPath);
            return ApplyMergedToAssetPaths(config, paths);
        }

        public static int ApplyMergedToAssetPaths(TexRulesConfig config, IEnumerable<string> assetPaths)
        {
            if (config == null) return 0;
            var changedHashSet = new HashSet<SerializedObject>();
            int count = 0;
            var rules = config.rules ?? new List<TexRule>();
            int total = assetPaths.Count();
            int i = 0;

            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (var path in assetPaths)
                {
                    i++;
                    EditorUtility.DisplayProgressBar("TexRules Pro", $"Applying rules: {path}", (float)i / Math.Max(1, total));
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) continue;
                    var so = new SerializedObject(ti);
                    if (ApplyMergedToAssetPath(rules, path, so))
                    {
                        changedHashSet.Add(so);
                        count++;
                    }
                }

                foreach (var so in changedHashSet)
                {
                    if (so.hasModifiedProperties)
                    {
                        so.ApplyModifiedProperties();
                        var ti = so.targetObject as TextureImporter;                        
                        ti.SaveAndReimport();
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
            }
            return count;
        }

        private static bool ApplyMergedToAssetPath(List<TexRule> rules, string assetPath, SerializedObject so)
        {            
            if (so == null) return false;

            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rule in rules)
            {
                if (rule == null || !rule.enabled) continue;
                if (!rule.Matches(assetPath, so)) continue;

                if (rule.properties == null) continue;
                foreach (var kv in rule.properties)
                {
                    if (kv == null || string.IsNullOrEmpty(kv.key)) continue;
                    dict[kv.key] = kv.value ?? "";
                }
            }

            if (dict.Count == 0) return false;

            return ApplyPropertyDictToImporter(so, dict);
        }

        private static bool ApplyPropertyDictToImporter(SerializedObject so, Dictionary<string, string> dict)
        {
            if (so == null || dict == null || dict.Count == 0) return false;
            var properties = dict.Select(kv => new StringKV { key = kv.Key, value = kv.Value });
            return TextureImporterHelper.ApplyProperties(so, properties);
        }

        private static IEnumerable<string> GetSelectedTextureAssetPaths(bool includeFolders)
        {
            var selected = Selection.objects;
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var obj in selected)
            {
                var path = AssetDatabase.GetAssetPath(obj);
                if (string.IsNullOrEmpty(path)) continue;

                if (AssetDatabase.IsValidFolder(path))
                {
                    if (!includeFolders) continue;
                    var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { path });
                    foreach (var g in guids) paths.Add(AssetDatabase.GUIDToAssetPath(g));
                }
                else if (AssetImporter.GetAtPath(path) is TextureImporter)
                {
                    paths.Add(path);
                }
            }
            return paths;
        }
    }
}