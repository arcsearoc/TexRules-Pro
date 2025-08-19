using UnityEditor;
using UnityEngine;

namespace TexRulesPro
{
    public class AboutWindow : EditorWindow
    {
        private const string PLUGIN_NAME = "TexRules Pro";
        private const string VERSION = "1.0.0";
        private const string DESCRIPTION = "Unity 编辑器纹理资源管理系统";
        
        private Vector2 scrollPosition;
        private GUIStyle titleStyle;
        private GUIStyle headerStyle;
        private GUIStyle contentStyle;
        private GUIStyle versionStyle;

        public static void ShowWindow()
        {
            var window = GetWindow<AboutWindow>("关于 TexRules Pro");
            window.minSize = new Vector2(500, 600);
            window.maxSize = new Vector2(500, 600);
            window.Show();
        }

        private void OnEnable()
        {
            InitializeStyles();
        }

        private void InitializeStyles()
        {
            titleStyle = new GUIStyle();
            titleStyle.fontSize = 24;
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            titleStyle.normal.textColor = EditorGUIUtility.isProSkin ? Color.white : Color.black;

            headerStyle = new GUIStyle();
            headerStyle.fontSize = 16;
            headerStyle.fontStyle = FontStyle.Bold;
            headerStyle.normal.textColor = EditorGUIUtility.isProSkin ? new Color(0.8f, 0.8f, 0.8f) : new Color(0.2f, 0.2f, 0.2f);

            contentStyle = new GUIStyle(EditorStyles.label);
            contentStyle.fontSize = 12;
            contentStyle.wordWrap = true;
            contentStyle.richText = true;

            versionStyle = new GUIStyle();
            versionStyle.fontSize = 14;
            versionStyle.fontStyle = FontStyle.Italic;
            versionStyle.alignment = TextAnchor.MiddleCenter;
            versionStyle.normal.textColor = EditorGUIUtility.isProSkin ? new Color(0.7f, 0.7f, 0.7f) : new Color(0.4f, 0.4f, 0.4f);
        }

        private void OnGUI()
        {
            if (titleStyle == null) InitializeStyles();

            EditorGUILayout.BeginVertical();
            
            // 标题区域
            EditorGUILayout.Space(20);
            EditorGUILayout.LabelField(PLUGIN_NAME, titleStyle);
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField($"版本 {VERSION}", versionStyle);
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField(DESCRIPTION, EditorStyles.centeredGreyMiniLabel);
            
            EditorGUILayout.Space(20);
            
            // 分割线
            DrawSeparator();
            
            // 滚动区域
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            
            // 核心定位
            DrawSection("🎯 核心定位", 
                "Unity 编辑器纹理资源自动化管理系统，通过规则组合实现纹理导入设置的批量配置、多平台适配与标准化管理，解决大型项目中纹理资源参数设置效率低、配置不一致、缺乏灵活性等痛点。");
            
            // 核心功能
            DrawSection("⚡ 核心功能", 
                "• <b>可拖动规则编辑器</b> - 支持拖拽排序设置优先级\n" +
                "• <b>智能匹配系统</b> - 路径/正则/文件夹/扩展名匹配，支持\"非\"条件\n" +
                "• <b>灵活属性配置</b> - 基于字符串键值对，支持平台后缀（@Android/@iPhone等）\n" +
                "• <b>智能提词器</b> - JSON配置化的建议系统，支持模糊搜索和快速添加\n" +
                "• <b>批量应用功能</b> - 一键应用到选中资源或全项目纹理\n" +
                "• <b>预设管理</b> - 支持导入/导出规则集，便于团队共享");
            
            // 技术特性
            DrawSection("🔧 技术特性", 
                "• <b>可扩展架构</b> - 支持用字符串形式自定义属性配置项\n" +
                "• <b>规则引擎系统</b> - 规则生命周期管理（创建/编辑/复制/删除/启用/禁用）\n" +
                "• <b>规则优先级机制</b> - 支持多规则冲突时的执行顺序定义\n" +
                "• <b>多维度匹配条件</b> - 路径匹配、正则表达式、文件/文件夹选择\n" +
                "• <b>逻辑表达式组合</b> - 与/或/非条件嵌套，实现复杂匹配逻辑");
            
            // 使用方法
            DrawSection("📖 使用方法", 
                "1. 菜单：<b>TexRules Pro → Rule Editor</b> 打开主界面\n" +
                "2. 左侧拖拽排序规则，右侧编辑条件和属性\n" +
                "3. 使用智能提词器快速查找和添加属性\n" +
                "4. 通过编辑 <b>SmartInputSuggestions.json</b> 自定义建议内容\n" +
                "5. 使用批量应用功能对纹理资源应用规则");
            
            // 扩展性
            DrawSection("🚀 扩展性", 
                "• <b>JSON配置化</b> - 智能提词器建议可通过JSON文件自定义\n" +
                "• <b>团队协作</b> - 规则预设可导入导出，支持版本控制\n" +
                "• <b>平台适配</b> - 支持Android、iPhone、PC、WebGL等多平台配置\n" +
                "• <b>无代码扩展</b> - 新增属性无需修改代码，只需配置即可");
            
            EditorGUILayout.Space(20);
            
            // 版权信息
            DrawSeparator();
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("灵活纹理分组管理解决方案", EditorStyles.centeredGreyMiniLabel);
            
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawSection(string title, string content)
        {
            EditorGUILayout.Space(15);
            EditorGUILayout.LabelField(title, headerStyle);
            EditorGUILayout.Space(5);
            
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField(content, contentStyle);
            EditorGUILayout.Space(5);
            EditorGUILayout.EndVertical();
        }

        private void DrawSeparator()
        {
            EditorGUILayout.Space(5);
            var rect = EditorGUILayout.GetControlRect(false, 1);
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(0.3f, 0.3f, 0.3f) : new Color(0.7f, 0.7f, 0.7f));
            EditorGUILayout.Space(5);
        }
    }
}