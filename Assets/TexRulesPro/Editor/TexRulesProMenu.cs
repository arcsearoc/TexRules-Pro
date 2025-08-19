using UnityEditor;

namespace TexRulesPro
{
    public static class TexRulesProMenu
    {
        [MenuItem("TexRules Pro/Rule Editor")]
        public static void OpenRuleEditor()
        {
            RuleEditorWindow.ShowWindow();
        }

        [MenuItem("TexRules Pro/About", priority = 100)]
        public static void ShowAbout()
        {
            AboutWindow.ShowWindow();
        }
    }
}
