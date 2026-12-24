#if UNITY_EDITOR
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

// Save results from both MCP and Test Runner runs, even if the MCP session drops.
[InitializeOnLoad]
public static class Level5RegressionRunner
{
    private static readonly TestRunnerApi Api;

    static Level5RegressionRunner()
    {
        Api = ScriptableObject.CreateInstance<TestRunnerApi>();
        Api.hideFlags = HideFlags.HideAndDontSave;
        Api.RegisterCallbacks(new ReportCallbacks());
    }

    [MenuItem("Tools/Level 5/Run Combat Regression Tests")]
    public static void Run()
    {
        Api.Execute(new ExecutionSettings(new Filter
        {
            testMode = TestMode.PlayMode,
            assemblyNames = new[] { "EndlessHour.Level5.Tests" }
        }));
    }

    [MenuItem("Tools/Level 5/Run Combat Regression Tests", true)]
    private static bool CanRun()
    {
        return !EditorApplication.isCompiling && !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private sealed class ReportCallbacks : ICallbacks
    {
        public void RunStarted(ITestAdaptor tests) { }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }

        public void RunFinished(ITestResultAdaptor result)
        {
            ITestResultAdaptor combat = FindCombatResults(result);
            if (combat == null) return;
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Documentation/TestResults"));
            Directory.CreateDirectory(directory);
            int total = combat.PassCount + combat.FailCount + combat.SkipCount + combat.InconclusiveCount;
            string path = Path.Combine(directory, total == combat.Test.TestCaseCount
                ? "level5-latest.xml" : "level5-focused.xml");
            using (XmlWriter writer = XmlWriter.Create(path, new XmlWriterSettings { Indent = true }))
                combat.ToXml().WriteTo(writer);
            Debug.Log(string.Format("Level 5 regression results: {0} passed, {1} failed, {2} skipped. Saved to {3}",
                combat.PassCount, combat.FailCount, combat.SkipCount, path));
        }

        private static ITestResultAdaptor FindCombatResults(ITestResultAdaptor result)
        {
            if (result.Name == "EndlessHour.Level5.Tests.dll" || result.Name == "EndlessHour.Level5.Tests") return result;
            if (!result.HasChildren) return null;
            foreach (ITestResultAdaptor child in result.Children)
            {
                ITestResultAdaptor match = FindCombatResults(child);
                if (match != null) return match;
            }
            return null;
        }
    }
}
#endif
