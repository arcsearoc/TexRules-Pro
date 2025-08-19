using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace TexRulesPro
{
    [System.Serializable]
    public class SmartInputSuggestion
    {
        public string key;
        public string value;
        public string description;
        public string category;

        public SmartInputSuggestion(string key, string value, string description, string category = "")
        {
            this.key = key;
            this.value = value;
            this.description = description;
            this.category = category;
        }
    }

    public class RuleEditorWindow : EditorWindow
    {
        private TexRulesConfig _config;
        private SerializedObject _so;
        private SerializedProperty _rulesProp;

        private ReorderableList _rulesList;
        private ReorderableList _conditionsList;
        private ReorderableList _propertiesList;

        private int _selectedIndex = -1;
        private Vector2 _leftScroll;
        private Vector2 _rightScroll;

        // 智能提词器相关
        private string _smartInputText = "";
        private Vector2 _smartInputScroll;
        private bool _showSmartInput = true;
        private List<SmartInputSuggestion> _filteredSuggestions = new List<SmartInputSuggestion>();
        
        // 添加模式选择
        private int _addMode = 1; // 0: 搜索条件, 1: 目标纹理参数 (默认选中第二个)

        [MenuItem("TexRules Pro/Rule Editor")]
        public static void ShowWindow()
        {
            var win = GetWindow<RuleEditorWindow>("TexRules Pro");
            win.minSize = new Vector2(900, 500);
            win.Show();
        }
        private List<SmartInputSuggestion> _allSuggestions = new List<SmartInputSuggestion>();

        private void OnEnable()
        {
            _config = TexRulesConfig.LoadOrCreate();
            if (_config != null)
            {
                _so = new SerializedObject(_config);
                _rulesProp = _so.FindProperty("rules");
                BuildRulesList();
                InitializeSmartInputSuggestions();
            }
            else
            {
                Debug.LogError("TexRules Pro: 无法加载或创建配置文件");
            }
        }

        private void OnGUI()
        {
            _so.Update();

            DrawTopToolbar();

            EditorGUILayout.Space(4);

            EditorGUILayout.BeginHorizontal();

            // 左侧：可拖动规则列表（第一排）
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width * 0.45f));
            EditorGUILayout.LabelField("规则列表（拖动排序 = 优先级）", EditorStyles.boldLabel);
            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll);
            _rulesList.DoLayoutList();
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            // 右侧：选中规则详情（第二排：逻辑表达式/条件 + 属性）
            EditorGUILayout.BeginVertical();
            DrawSelectedRuleDetail();
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();

            // 第三排：Rule Builder 按钮 + 批处理按钮 + 预设导入导出
            EditorGUILayout.Space(6);
            DrawBottomBar();

            if (GUI.changed)
            {
                _so.ApplyModifiedProperties();
                _config.Save();
            }
        }

        private void DrawTopToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("新增规则", EditorStyles.toolbarButton))
            {
                AddRule();
            }

            GUI.enabled = _selectedIndex >= 0 && _selectedIndex < _rulesProp.arraySize;
            if (GUILayout.Button("复制规则", EditorStyles.toolbarButton))
            {
                DuplicateSelectedRule();
            }
            if (GUILayout.Button("删除规则", EditorStyles.toolbarButton))
            {
                RemoveSelectedRule();
            }
            GUI.enabled = true;

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("打开配置资产", EditorStyles.toolbarButton))
            {
                Selection.activeObject = _config;
                EditorGUIUtility.PingObject(_config);
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawSelectedRuleDetail()
        {
            if (_selectedIndex < 0 || _selectedIndex >= _rulesProp.arraySize)
            {
                EditorGUILayout.HelpBox("请选择左侧列表中的一条规则进行编辑。", MessageType.Info);
                return;
            }

            var ruleProp = _rulesProp.GetArrayElementAtIndex(_selectedIndex);
            EditorGUILayout.LabelField("规则详情", EditorStyles.boldLabel);

            EditorGUILayout.BeginVertical("box");
            {
                EditorGUILayout.BeginHorizontal();
                // 智能提词器
                DrawSmartInputHelper();

                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(4);

                // 匹配条件（逻辑编辑）
                EditorGUILayout.LabelField("匹配条件（与/或/非：当前实现为 AND + 非）", EditorStyles.boldLabel);
                EnsureConditionsList(ruleProp);
                _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll, GUILayout.MinHeight(160));
                _conditionsList.DoLayoutList();
                EditorGUILayout.EndScrollView();

                EditorGUILayout.Space(6);

                // 属性键值对
                EditorGUILayout.LabelField("要设置的纹理属性（字符串键值，支持 @平台 后缀）", EditorStyles.boldLabel);
                EnsurePropertiesList(ruleProp);
                
                // 添加滚动视图
                EditorGUILayout.BeginVertical(GUILayout.MinHeight(160));
                _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);
                _propertiesList.DoLayoutList();
                EditorGUILayout.EndScrollView();
                EditorGUILayout.EndVertical();

            }
            EditorGUILayout.EndVertical();
        }

        private void DrawBottomBar()
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("应用到选中"))
            {
                int n = TextureImportApplier.ApplyToSelectionMerged(_config);
                EditorUtility.DisplayDialog("TexRules Pro", $"完成，对 {n} 个纹理应用规则。", "OK");
            }

            if (GUILayout.Button("应用到全项目纹理"))
            {
                if (EditorUtility.DisplayDialog("TexRules Pro", "将对项目中所有 Texture2D 应用当前规则集，继续吗？", "继续", "取消"))
                {
                    int n = TextureImportApplier.ApplyAllTexturesMerged(_config);
                    EditorUtility.DisplayDialog("TexRules Pro", $"完成，对 {n} 个纹理应用规则。", "OK");
                }
            }

            if (GUILayout.Button("导出预设"))
            {
                string dir = "Assets/TexRulesPro/Presets";
                Directory.CreateDirectory(dir);
                string path = EditorUtility.SaveFilePanel("导出 TexRules 预设", dir, "TexRulesPreset.json", "json");
                if (!string.IsNullOrEmpty(path))
                {
                    _config.ExportToJson(path);
                    EditorUtility.DisplayDialog("TexRules Pro", "预设导出完成。", "OK");
                }
            }

            if (GUILayout.Button("导入预设"))
            {
                string path = EditorUtility.OpenFilePanel("导入 TexRules 预设", "", "json");
                if (!string.IsNullOrEmpty(path))
                {
                    _config.ImportFromJson(path);
                    _so = new SerializedObject(_config);
                    _rulesProp = _so.FindProperty("rules");
                    BuildRulesList();
                    Repaint();
                    EditorUtility.DisplayDialog("TexRules Pro", "预设导入完成。", "OK");
                }
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void BuildRulesList()
        {
            _rulesList = new ReorderableList(_so, _rulesProp, true, true, true, true);

            _rulesList.drawHeaderCallback = rect =>
            {
                EditorGUI.LabelField(rect, "规则（拖动改变优先级；列表下方按钮用于增删）");
            };

            _rulesList.onAddCallback = list => { AddRule(); };

            _rulesList.onRemoveCallback = list =>
            {
                if (list.index >= 0 && list.index < _rulesProp.arraySize)
                {
                    _rulesProp.DeleteArrayElementAtIndex(list.index);
                    _selectedIndex = Mathf.Clamp(_selectedIndex, 0, _rulesProp.arraySize - 1);
                    _so.ApplyModifiedProperties();
                    _config.Save();
                }
            };

            _rulesList.onReorderCallback = list =>
            {
                _so.ApplyModifiedProperties();
                _config.Save();
            };

            _rulesList.onSelectCallback = list =>
            {
                _selectedIndex = list.index;
                Repaint();
            };

            _rulesList.elementHeight = EditorGUIUtility.singleLineHeight + 8;

            _rulesList.drawElementCallback = (rect, index, isActive, isFocused) =>
            {
                if (index < 0 || index >= _rulesProp.arraySize) return;
                var e = _rulesProp.GetArrayElementAtIndex(index);
                var nameProp = e.FindPropertyRelative("name");
                var enabledProp = e.FindPropertyRelative("enabled");
                var conds = e.FindPropertyRelative("conditions");
                var props = e.FindPropertyRelative("properties");

                rect.y += 2; rect.height = EditorGUIUtility.singleLineHeight;

                var toggleRect = new Rect(rect.x, rect.y, 50, rect.height);
                var nameRect = new Rect(rect.x + 52, rect.y, rect.width - 320, rect.height);
                var applyBtnRect = new Rect(rect.x + rect.width - 310, rect.y, 100, rect.height);
                var infoRect = new Rect(rect.x + rect.width - 200, rect.y, 200, rect.height);

                enabledProp.boolValue = EditorGUI.ToggleLeft(toggleRect, "启用", enabledProp.boolValue);
                nameProp.stringValue = EditorGUI.TextField(nameRect, nameProp.stringValue);
                
                // 添加应用当前规则按钮
                if (GUI.Button(applyBtnRect, "应用此规则"))
                {
                    ApplySingleRule(index);
                }

                string info = $"条件:{conds.arraySize}  属性:{props.arraySize}";
                EditorGUI.LabelField(infoRect, info);
            };
        }

        private void EnsureConditionsList(SerializedProperty ruleProp)
        {
            var condsProp = ruleProp.FindPropertyRelative("conditions");
            if (_conditionsList != null && _conditionsList.serializedProperty == condsProp) return;

            _conditionsList = new ReorderableList(_so, condsProp, true, true, true, true);
            _conditionsList.drawHeaderCallback = rect => { EditorGUI.LabelField(rect, "条件（AND 组合，可勾选 非）"); };
            _conditionsList.elementHeight = EditorGUIUtility.singleLineHeight + 8;
            _conditionsList.onAddCallback = list =>
            {
                int i = condsProp.arraySize;
                condsProp.InsertArrayElementAtIndex(i);
                var elem = condsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("type").enumValueIndex = (int)MatchCondition.MatchType.PathContains;
                elem.FindPropertyRelative("pattern").stringValue = "";
                elem.FindPropertyRelative("not").boolValue = false;
                _so.ApplyModifiedProperties();
                _config.Save();
            };
            _conditionsList.drawElementCallback = (rect, index, isActive, isFocused) =>
            {
                if (index < 0 || index >= condsProp.arraySize) return;
                var elem = condsProp.GetArrayElementAtIndex(index);
                rect.y += 2; rect.height = EditorGUIUtility.singleLineHeight;

                var notRect = new Rect(rect.x, rect.y, 30, rect.height);
                var typeRect = new Rect(rect.x + 34, rect.y, 140, rect.height);
                var patRect = new Rect(rect.x + 180, rect.y, rect.width - 180, rect.height);

                var notProp = elem.FindPropertyRelative("not");
                var typeProp = elem.FindPropertyRelative("type");
                var patProp = elem.FindPropertyRelative("pattern");

                notProp.boolValue = EditorGUI.ToggleLeft(notRect, "非", notProp.boolValue);
                typeProp.enumValueIndex = EditorGUI.Popup(typeRect, typeProp.enumValueIndex, typeProp.enumDisplayNames);
                patProp.stringValue = EditorGUI.TextField(patRect, patProp.stringValue);
            };
        }

        private void EnsurePropertiesList(SerializedProperty ruleProp)
        {
            var propsProp = ruleProp.FindPropertyRelative("properties");
            if (_propertiesList != null && _propertiesList.serializedProperty == propsProp) return;

            _propertiesList = new ReorderableList(_so, propsProp, true, true, true, true);
            _propertiesList.drawHeaderCallback = rect => { EditorGUI.LabelField(rect, "属性键值（支持 @平台 后缀，如 maxTextureSize@Android）"); };
            _propertiesList.elementHeight = EditorGUIUtility.singleLineHeight + 8;
            _propertiesList.onAddCallback = list =>
            {
                int i = propsProp.arraySize;
                propsProp.InsertArrayElementAtIndex(i);
                var elem = propsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("key").stringValue = "";
                elem.FindPropertyRelative("value").stringValue = "";
                _so.ApplyModifiedProperties();
                _config.Save();
            };
            _propertiesList.drawElementCallback = (rect, index, isActive, isFocused) =>
            {
                if (index < 0 || index >= propsProp.arraySize) return;
                var elem = propsProp.GetArrayElementAtIndex(index);
                rect.y += 2; rect.height = EditorGUIUtility.singleLineHeight;

                float half = rect.width / 2f;
                var keyRect = new Rect(rect.x, rect.y, half - 4, rect.height);
                var valRect = new Rect(rect.x + half, rect.y, half, rect.height);

                var keyProp = elem.FindPropertyRelative("key");
                var valProp = elem.FindPropertyRelative("value");

                keyProp.stringValue = EditorGUI.TextField(keyRect, keyProp.stringValue);
                valProp.stringValue = EditorGUI.TextField(valRect, valProp.stringValue);
            };
        }

        private void AddRule()
        {
            int i = _rulesProp.arraySize;
            _rulesProp.InsertArrayElementAtIndex(i);
            var ruleProp = _rulesProp.GetArrayElementAtIndex(i);
            ruleProp.FindPropertyRelative("name").stringValue = "New Rule";
            ruleProp.FindPropertyRelative("enabled").boolValue = true;

            var conds = ruleProp.FindPropertyRelative("conditions");
            conds.arraySize = 1;
            var c = conds.GetArrayElementAtIndex(0);
            c.FindPropertyRelative("type").enumValueIndex = (int)MatchCondition.MatchType.PathContains;
            c.FindPropertyRelative("pattern").stringValue = "Assets/";
            c.FindPropertyRelative("not").boolValue = false;

            var props = ruleProp.FindPropertyRelative("properties");
            props.arraySize = 0;

            _selectedIndex = i;
            _so.ApplyModifiedProperties();
            _config.Save();
        }

        private void DuplicateSelectedRule()
        {
            if (_selectedIndex < 0 || _selectedIndex >= _rulesProp.arraySize) return;
            _rulesProp.InsertArrayElementAtIndex(_selectedIndex + 1);
            var src = _rulesProp.GetArrayElementAtIndex(_selectedIndex);
            var dst = _rulesProp.GetArrayElementAtIndex(_selectedIndex + 1);
            CopySerializedElement(src, dst);
            dst.FindPropertyRelative("name").stringValue += " (Copy)";
            _selectedIndex = _selectedIndex + 1;
            _so.ApplyModifiedProperties();
            _config.Save();
        }

        private void RemoveSelectedRule()
        {
            if (_selectedIndex < 0 || _selectedIndex >= _rulesProp.arraySize) return;
            _rulesProp.DeleteArrayElementAtIndex(_selectedIndex);
            _selectedIndex = Mathf.Clamp(_selectedIndex - 1, 0, _rulesProp.arraySize - 1);
            _so.ApplyModifiedProperties();
            _config.Save();
        }
        
        /// <summary>
        /// 应用单个规则到选中的纹理
        /// </summary>
        /// <param name="ruleIndex">要应用的规则索引</param>
        private void ApplySingleRule(int ruleIndex)
        {
            if (ruleIndex < 0 || ruleIndex >= _rulesProp.arraySize) return;
            
            // 创建一个临时配置，只包含选中的规则
            var tempConfig = ScriptableObject.CreateInstance<TexRulesConfig>();
            tempConfig.rules = new List<TexRule>();
            
            // 复制选中的规则
            var ruleProp = _rulesProp.GetArrayElementAtIndex(ruleIndex);
            var rule = new TexRule();
            
            // 复制规则属性
            rule.name = ruleProp.FindPropertyRelative("name").stringValue;
            rule.enabled = ruleProp.FindPropertyRelative("enabled").boolValue;
            
            // 复制条件
            var condsProp = ruleProp.FindPropertyRelative("conditions");
            rule.conditions = new List<MatchCondition>();
            for (int i = 0; i < condsProp.arraySize; i++)
            {
                var condProp = condsProp.GetArrayElementAtIndex(i);
                var cond = new MatchCondition();
                cond.type = (MatchCondition.MatchType)condProp.FindPropertyRelative("type").enumValueIndex;
                cond.pattern = condProp.FindPropertyRelative("pattern").stringValue;
                cond.not = condProp.FindPropertyRelative("not").boolValue;
                rule.conditions.Add(cond);
            }
            
            // 复制属性
            var propsProp = ruleProp.FindPropertyRelative("properties");
            rule.properties = new List<StringKV>();
            for (int i = 0; i < propsProp.arraySize; i++)
            {
                var propProp = propsProp.GetArrayElementAtIndex(i);
                var prop = new StringKV();
                prop.key = propProp.FindPropertyRelative("key").stringValue;
                prop.value = propProp.FindPropertyRelative("value").stringValue;
                rule.properties.Add(prop);
            }
            
            // 添加到临时配置
            tempConfig.rules.Add(rule);
            
            // 应用到选中的纹理
            int n = TextureImportApplier.ApplyToSelectionMerged(tempConfig);
            EditorUtility.DisplayDialog("TexRules Pro", $"完成，对 {n} 个纹理应用规则 \"{rule.name}\"。", "确定");
            
            // 销毁临时配置
            ScriptableObject.DestroyImmediate(tempConfig);
        }

        private void CopySerializedElement(SerializedProperty src, SerializedProperty dst)
        {
            // 复制 name/enabled
            dst.FindPropertyRelative("name").stringValue = src.FindPropertyRelative("name").stringValue;
            dst.FindPropertyRelative("enabled").boolValue = src.FindPropertyRelative("enabled").boolValue;

            // 复制 conditions
            var srcConds = src.FindPropertyRelative("conditions");
            var dstConds = dst.FindPropertyRelative("conditions");
            dstConds.arraySize = srcConds.arraySize;
            for (int i = 0; i < srcConds.arraySize; i++)
            {
                var s = srcConds.GetArrayElementAtIndex(i);
                var d = dstConds.GetArrayElementAtIndex(i);
                d.FindPropertyRelative("type").enumValueIndex = s.FindPropertyRelative("type").enumValueIndex;
                d.FindPropertyRelative("pattern").stringValue = s.FindPropertyRelative("pattern").stringValue;
                d.FindPropertyRelative("not").boolValue = s.FindPropertyRelative("not").boolValue;
            }

            // 复制 properties
            var srcProps = src.FindPropertyRelative("properties");
            var dstProps = dst.FindPropertyRelative("properties");
            dstProps.arraySize = srcProps.arraySize;
            for (int i = 0; i < srcProps.arraySize; i++)
            {
                var s = srcProps.GetArrayElementAtIndex(i);
                var d = dstProps.GetArrayElementAtIndex(i);
                d.FindPropertyRelative("key").stringValue = s.FindPropertyRelative("key").stringValue;
                d.FindPropertyRelative("value").stringValue = s.FindPropertyRelative("value").stringValue;
            }
        }


        private void AddPropertyKV(string key, string value)
        {
            if (_selectedIndex < 0 || _selectedIndex >= _rulesProp.arraySize) return;
            var rule = _rulesProp.GetArrayElementAtIndex(_selectedIndex);
            var props = rule.FindPropertyRelative("properties");
            int i = props.arraySize;
            props.InsertArrayElementAtIndex(i);
            var e = props.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("key").stringValue = key;
            e.FindPropertyRelative("value").stringValue = value;
            _so.ApplyModifiedProperties(); _config.Save();
        }

        private void AddSearchCondition(string key, string value)
        {
            if (_selectedIndex < 0 || _selectedIndex >= _rulesProp.arraySize) return;
            var rule = _rulesProp.GetArrayElementAtIndex(_selectedIndex);
            var conds = rule.FindPropertyRelative("conditions");
            int i = conds.arraySize;
            conds.InsertArrayElementAtIndex(i);
            var e = conds.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("type").enumValueIndex = (int)MatchCondition.MatchType.TextureProperty;
            e.FindPropertyRelative("pattern").stringValue = $"{key}={value}";
            e.FindPropertyRelative("not").boolValue = false;
            _so.ApplyModifiedProperties(); _config.Save();
        }

        private void DrawSmartInputHelper()
        {
            EditorGUILayout.BeginVertical("box");
            
            EditorGUILayout.BeginHorizontal();
            _showSmartInput = EditorGUILayout.Foldout(_showSmartInput, "智能提词器（输入关键词快速查找属性）", true);
            
            if (_showSmartInput)
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("重载配置", GUILayout.Width(80)))
                {
                    LoadSuggestionsFromJson();
                    UpdateFilteredSuggestions();
                    Debug.Log("TexRules Pro: 已重新加载智能提词器配置");
                }
                if (GUILayout.Button("编辑配置", GUILayout.Width(80)))
                {
                    var jsonAsset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/TexRulesPro/Editor/Data/TexturePropertyDefinitions.json");
                    Selection.activeObject = jsonAsset;
                    EditorGUIUtility.PingObject(jsonAsset);
                }
            }
            
            EditorGUILayout.EndHorizontal();

            if (_showSmartInput)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("搜索:", GUILayout.Width(40));
                
                EditorGUI.BeginChangeCheck();
                _smartInputText = EditorGUILayout.TextField(_smartInputText);
                if (EditorGUI.EndChangeCheck())
                {
                    UpdateFilteredSuggestions();
                }
                
                if (GUILayout.Button("清空", GUILayout.Width(50)))
                {
                    _smartInputText = "";
                    UpdateFilteredSuggestions();
                    GUI.FocusControl(null);
                }

                // 添加模式选择单选框
                //EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("选择列表:", GUILayout.Width(60));

                bool newSearchCondition = GUILayout.Toggle(_addMode == 0, "匹配条件", EditorStyles.radioButton);
                bool newTargetProperty = GUILayout.Toggle(_addMode == 1, "要设置的纹理属性", EditorStyles.radioButton);
                
                // 检测点击事件并切换状态
                if (newSearchCondition && _addMode != 0)
                {
                    _addMode = 0;
                }
                else if (newTargetProperty && _addMode != 1)
                {
                    _addMode = 1;
                }


                EditorGUILayout.EndHorizontal();

                if (_filteredSuggestions.Count > 0)
                {
                    EditorGUILayout.Space(4);
                    _smartInputScroll = EditorGUILayout.BeginScrollView(_smartInputScroll, GUILayout.MinHeight(150), GUILayout.MaxHeight(200));
                    
                    foreach (var suggestion in _filteredSuggestions)
                    {
                        EditorGUILayout.BeginHorizontal("box", GUILayout.MinHeight(50));
                        
                        // 显示建议项
                        EditorGUILayout.BeginVertical();
                        EditorGUILayout.BeginHorizontal();
                        EditorGUILayout.LabelField($"{suggestion.key} = {suggestion.value}", EditorStyles.boldLabel);
                        if (!string.IsNullOrEmpty(suggestion.category))
                        {
                            var categoryStyle = new GUIStyle(EditorStyles.miniLabel);
                            categoryStyle.normal.textColor = Color.gray;
                            EditorGUILayout.LabelField($"[{suggestion.category}]", categoryStyle, GUILayout.Width(80));
                        }
                        EditorGUILayout.EndHorizontal();
                        
                        if (!string.IsNullOrEmpty(suggestion.description))
                        {
                            var descStyle = new GUIStyle(EditorStyles.largeLabel);
                            descStyle.normal.textColor = Color.white;
                            EditorGUILayout.LabelField(suggestion.description, descStyle);
                        }
                        EditorGUILayout.EndVertical();
                        
                        // 操作按钮
                        EditorGUILayout.BeginVertical(GUILayout.Width(130));
                        EditorGUILayout.Space(2);
                        if (GUILayout.Button("复制键", GUILayout.Height(18)))
                        {
                            EditorGUIUtility.systemCopyBuffer = suggestion.key;
                            Debug.Log($"已复制到剪贴板: {suggestion.key}");
                            // 刷新提示词列表
                            UpdateFilteredSuggestions();
                        }
                        if (GUILayout.Button("复制键值对", GUILayout.Height(18)))
                        {
                            EditorGUIUtility.systemCopyBuffer = $"{suggestion.key}={suggestion.value}";
                            Debug.Log($"已复制到剪贴板: {suggestion.key}={suggestion.value}");
                            // 刷新提示词列表
                            UpdateFilteredSuggestions();
                        }
                        if (GUILayout.Button("添加到规则", GUILayout.Height(18)))
                        {
                            if (_addMode == 0) // 搜索条件
                            {
                                AddSearchCondition(suggestion.key, suggestion.value);
                                Debug.Log($"已添加搜索条件: {suggestion.key}={suggestion.value}");
                            }
                            else // 目标纹理参数
                            {
                                AddPropertyKV(suggestion.key, suggestion.value);
                                Debug.Log($"已添加属性: {suggestion.key}={suggestion.value}");
                            }
                            // 刷新提示词列表
                            UpdateFilteredSuggestions();
                        }
                        EditorGUILayout.Space(2);
                        EditorGUILayout.EndVertical();
                        
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.Space(2);
                    }
                    
                    EditorGUILayout.EndScrollView();
                }
                else if (!string.IsNullOrEmpty(_smartInputText))
                {
                    EditorGUILayout.HelpBox("未找到匹配的建议项", MessageType.Info);
                }
            }
            
            EditorGUILayout.EndVertical();
        }

        [System.Serializable]
        private class SuggestionsData
        {
            public List<SmartInputSuggestion> suggestions = new List<SmartInputSuggestion>();
        }

        private void InitializeSmartInputSuggestions()
        {
            _allSuggestions.Clear();
            LoadSuggestionsFromJson();
            UpdateFilteredSuggestions();
        }

        [System.Serializable]
        private class PropertySuggestion
        {
            public string value;
            public string description;
            public string category;
        }

        [System.Serializable]
        private class PropertyDefinition
        {
            public string name;
            public List<PropertySuggestion> suggestions;
        }

        [System.Serializable]
        private class PlatformSuggestionValue
        {
            public string value;
            public string description;
            public string category;
        }

        [System.Serializable]
        private class PlatformSuggestion
        {
            public string platform;
            public List<PlatformSuggestionValue> values;
        }

        [System.Serializable]
        private class PlatformPropertyDefinition
        {
            public string name;
            public List<PlatformSuggestion> suggestions;
        }

        [System.Serializable]
        private class MatchingPattern
        {
            public string key;
            public string value;
            public string description;
            public string category;
        }

        [System.Serializable]
        private class TexturePropertyDefinitions
        {
            public Dictionary<string, PropertyDefinition> generalProperties;
            public Dictionary<string, PlatformPropertyDefinition> platformProperties;
            public List<MatchingPattern> matchingPatterns;
        }

        private void LoadSuggestionsFromJson()
        {
            const string generalJsonPath = "Assets/TexRulesPro/Editor/Data/TexturePropertyDefinitions.json";
            const string platformJsonPath = "Assets/TexRulesPro/Editor/Data/PlatformTexturePropertyDefinitions.json";
            
            _allSuggestions.Clear();

            string generalJsonContent = File.ReadAllText(generalJsonPath);
            ParseGeneralPropertiesFromJson(generalJsonContent);

            string platformJsonContent = File.ReadAllText(platformJsonPath);
            ParsePlatformPropertiesFromJson(platformJsonContent);
            
            Debug.Log($"TexRules Pro: 加载了 {_allSuggestions.Count} 个智能提词建议");
        }
        
        private void ParseGeneralPropertiesFromJson(string jsonContent)
        {
            jsonContent = jsonContent.Trim();
            int generalStart = jsonContent.IndexOf("\"generalProperties\"");
            ParseGeneralProperties(jsonContent, generalStart);
        }

        private void ParsePlatformPropertiesFromJson(string jsonContent)
        {
            jsonContent = jsonContent.Trim();
            int platformStart = jsonContent.IndexOf("\"platformProperties\"");
            ParsePlatformProperties(jsonContent, platformStart);
        }

        private void ParseGeneralProperties(string jsonContent, int startIndex)
        {
            int objStart = jsonContent.IndexOf('{', startIndex);
            if (objStart < 0) return;
            int objEnd = FindMatchingBrace(jsonContent, objStart);
            if (objEnd < 0) return;

            string generalPropsContent = jsonContent.Substring(objStart + 1, objEnd - objStart - 1);

            int currentPos = 0;
            while (currentPos < generalPropsContent.Length)
            {
                int keyStart = generalPropsContent.IndexOf('"', currentPos);
                if (keyStart < 0) break;
                int keyEnd = generalPropsContent.IndexOf('"', keyStart + 1);
                if (keyEnd < 0) break;
                string propKey = generalPropsContent.Substring(keyStart + 1, keyEnd - keyStart - 1);

                int propValueStart = generalPropsContent.IndexOf('{', keyEnd);
                if (propValueStart < 0) break;
                int propValueEnd = FindMatchingBrace(generalPropsContent, propValueStart);
                if (propValueEnd < 0) break;
                
                string propContent = generalPropsContent.Substring(propValueStart, propValueEnd - propValueStart + 1);

                int suggestionsStart = propContent.IndexOf("\"suggestions\"");
                if (suggestionsStart >= 0)
                {
                    int suggestionsArrayStart = propContent.IndexOf('[', suggestionsStart);
                    if (suggestionsArrayStart >= 0)
                    {
                        int suggestionsArrayEnd = FindMatchingBracket(propContent, suggestionsArrayStart);
                        if (suggestionsArrayEnd >= 0)
                        {
                            string suggestionsContent = propContent.Substring(suggestionsArrayStart + 1, suggestionsArrayEnd - suggestionsArrayStart - 1);
                            ParseSuggestions(propKey, suggestionsContent);
                        }
                    }
                }
                
                currentPos = propValueEnd + 1;
            }
        }

        private void ParsePlatformProperties(string jsonContent, int startIndex)
        {
            int objStart = jsonContent.IndexOf('{', startIndex);
            if (objStart < 0) return;
            int objEnd = FindMatchingBrace(jsonContent, objStart);
            if (objEnd < 0) return;

            string platformPropsContent = jsonContent.Substring(objStart + 1, objEnd - objStart - 1);

            int currentPos = 0;
            while (currentPos < platformPropsContent.Length)
            {
                int keyStart = platformPropsContent.IndexOf('"', currentPos);
                if (keyStart < 0) break;
                int keyEnd = platformPropsContent.IndexOf('"', keyStart + 1);
                if (keyEnd < 0) break;
                string propKey = platformPropsContent.Substring(keyStart + 1, keyEnd - keyStart - 1);

                int propValueStart = platformPropsContent.IndexOf('{', keyEnd);
                if (propValueStart < 0) break;
                int propValueEnd = FindMatchingBrace(platformPropsContent, propValueStart);
                if (propValueEnd < 0) break;
                
                string propContent = platformPropsContent.Substring(propValueStart, propValueEnd - propValueStart + 1);

                int suggestionsStart = propContent.IndexOf("\"suggestions\"");
                if (suggestionsStart >= 0)
                {
                    int suggestionsArrayStart = propContent.IndexOf('[', suggestionsStart);
                    if (suggestionsArrayStart >= 0)
                    {
                        int suggestionsArrayEnd = FindMatchingBracket(propContent, suggestionsArrayStart);
                        if (suggestionsArrayEnd >= 0)
                        {
                            string suggestionsContent = propContent.Substring(suggestionsArrayStart + 1, suggestionsArrayEnd - suggestionsArrayStart - 1);
                            ParsePlatformSuggestions(propKey, suggestionsContent);
                        }
                    }
                }
                
                currentPos = propValueEnd + 1;
            }
        }

        private void ParseSuggestions(string propKey, string suggestionsContent)
        {
            var suggestionMatches = System.Text.RegularExpressions.Regex.Matches(suggestionsContent, 
                @"\{([^{}]*)\}");
            
            foreach (System.Text.RegularExpressions.Match match in suggestionMatches)
            {
                string suggestionContent = match.Groups[1].Value;
                
                string value = ExtractJsonValue(suggestionContent, "value");
                string description = ExtractJsonValue(suggestionContent, "description");
                string category = ExtractJsonValue(suggestionContent, "category");
                
                if (!string.IsNullOrEmpty(value))
                {
                    _allSuggestions.Add(new SmartInputSuggestion(propKey, value, description, category));
                }
            }
        }

        private void ParsePlatformSuggestions(string propKey, string suggestionsContent)
        {
            int startIndex = 0;
            while (startIndex < suggestionsContent.Length)
            {
                int objStart = suggestionsContent.IndexOf('{', startIndex);
                if (objStart < 0) break;
                
                int objEnd = FindMatchingBrace(suggestionsContent, objStart);
                if (objEnd < 0) break;
                
                string platformObj = suggestionsContent.Substring(objStart + 1, objEnd - objStart - 1);
                
                string platform = ExtractJsonValue(platformObj, "platform");
                if (!string.IsNullOrEmpty(platform))
                {
                    int valuesStart = platformObj.IndexOf("\"values\"");
                    if (valuesStart >= 0)
                    {
                        int arrayStart = platformObj.IndexOf('[', valuesStart);
                        if (arrayStart >= 0)
                        {
                            int arrayEnd = FindMatchingBracket(platformObj, arrayStart);
                            if (arrayEnd >= 0)
                            {
                                string valuesArray = platformObj.Substring(arrayStart + 1, arrayEnd - arrayStart - 1);
                                
                                int valueStartIndex = 0;
                                while (valueStartIndex < valuesArray.Length)
                                {
                                    int valueObjStart = valuesArray.IndexOf('{', valueStartIndex);
                                    if (valueObjStart < 0) break;
                                    
                                    int valueObjEnd = FindMatchingBrace(valuesArray, valueObjStart);
                                    if (valueObjEnd < 0) break;
                                    
                                    string valueObj = valuesArray.Substring(valueObjStart + 1, valueObjEnd - valueObjStart - 1);
                                    
                                    string value = ExtractJsonValue(valueObj, "value");
                                    string description = ExtractJsonValue(valueObj, "description");
                                    string category = ExtractJsonValue(valueObj, "category");
                                    
                                    if (!string.IsNullOrEmpty(value))
                                    {
                                        _allSuggestions.Add(new SmartInputSuggestion($"{propKey}@{platform}", value, description, category));
                                    }
                                    
                                    valueStartIndex = valueObjEnd + 1;
                                }
                            }
                        }
                    }
                }
                
                startIndex = objEnd + 1;
            }
        }
        
        private int FindMatchingBracket(string content, int startIndex)
        {
            int bracketCount = 1;
            for (int i = startIndex + 1; i < content.Length; i++)
            {
                if (content[i] == '[') bracketCount++;
                else if (content[i] == ']') bracketCount--;
                
                if (bracketCount == 0) return i;
            }
            return -1;
        }

        private string ExtractJsonValue(string jsonContent, string key)
        {
            var match = System.Text.RegularExpressions.Regex.Match(jsonContent, 
                $@"""{key}""\s*:\s*""([^""]*)""");
            
            return match.Success ? match.Groups[1].Value : "";
        }

        private int FindMatchingBrace(string content, int startIndex)
        {
            int braceCount = 1;
            for (int i = startIndex + 1; i < content.Length; i++)
            {
                if (content[i] == '{') braceCount++;
                else if (content[i] == '}') braceCount--;
                
                if (braceCount == 0) return i;
            }
            return -1;
        }

        private void UpdateFilteredSuggestions()
        {
            _filteredSuggestions.Clear();
            
            HashSet<string> existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_selectedIndex >= 0 && _selectedIndex < _rulesProp.arraySize)
            {
                var ruleProp = _rulesProp.GetArrayElementAtIndex(_selectedIndex);
                var propsProp = ruleProp.FindPropertyRelative("properties");
                
                for (int i = 0; i < propsProp.arraySize; i++)
                {
                    var prop = propsProp.GetArrayElementAtIndex(i);
                    string key = prop.FindPropertyRelative("key").stringValue;
                    string value = prop.FindPropertyRelative("value").stringValue;
                    
                    if (!string.IsNullOrEmpty(key))
                    {
                        existingKeys.Add(key);
                        existingKeys.Add($"{key}={value}");
                    }
                }
            }
            
            if (string.IsNullOrEmpty(_smartInputText))
            {
                var filteredSuggestions = _allSuggestions
                    .Where(s => !existingKeys.Contains(s.key) && !existingKeys.Contains($"{s.key}={s.value}"))
                    .Take(20);
                
                _filteredSuggestions.AddRange(filteredSuggestions);
                return;
            }
            
            string searchText = _smartInputText.ToLowerInvariant();
            
            var matches = _allSuggestions
                .Where(s => (s.key.ToLowerInvariant().Contains(searchText) || 
                           s.value.ToLowerInvariant().Contains(searchText) ||
                           s.description.ToLowerInvariant().Contains(searchText) ||
                           s.category.ToLowerInvariant().Contains(searchText)) &&
                           !existingKeys.Contains(s.key) && 
                           !existingKeys.Contains($"{s.key}={s.value}"))
                .OrderBy(s => {
                    if (s.key.ToLowerInvariant() == searchText) return 0;
                    if (s.key.ToLowerInvariant().StartsWith(searchText)) return 1;
                    if (s.value.ToLowerInvariant().StartsWith(searchText)) return 2;
                    return 3;
                })
                .Take(15);
                
            _filteredSuggestions.AddRange(matches);
        }
    }
}