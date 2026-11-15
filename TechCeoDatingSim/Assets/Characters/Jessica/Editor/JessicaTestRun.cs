using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace TechCeoDatingSim.Jessica.EditorTools
{
    /// <summary>
    /// Runs Jessica's EditMode tests inside the open Editor and writes a short result file,
    /// so they can be checked without closing Unity. Menu: Tech CEO Dating Sim > Jessica > Run Jessica's tests.
    /// </summary>
    public static class JessicaTestRun
    {
        const string k_Assembly = "TechCeoDatingSim.Jessica.Tests";

        [MenuItem("Tech CEO Dating Sim/Jessica/Run Jessica's tests")]
        static void RunMenu()
        {
            Directory.CreateDirectory(JessicaBuilder.ReportFolder);
            Start(Path.Combine(JessicaBuilder.ReportFolder, "tests.txt"));
        }

        public static void Start(string resultPath)
        {
            TestRunnerApi api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Callbacks(api, resultPath));
            Filter filter = new Filter();
            filter.testMode = TestMode.EditMode;
            filter.assemblyNames = new[] { k_Assembly };
            api.Execute(new ExecutionSettings(filter));
        }

        sealed class Callbacks : ICallbacks
        {
            readonly TestRunnerApi m_Api;
            readonly string m_Path;
            readonly List<string> m_Lines = new List<string>();

            public Callbacks(TestRunnerApi api, string path)
            {
                m_Api = api;
                m_Path = path;
            }

            public void RunStarted(ITestAdaptor testsToRun) { }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.HasChildren) return; // only individual tests
                string line = result.TestStatus.ToString().ToUpperInvariant() + "  " + result.Name;
                if (result.TestStatus == TestStatus.Failed) line += "\n      " + (result.Message ?? "").Replace("\n", "\n      ");
                m_Lines.Add(line);
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                string summary = "Tests: " + result.PassCount + " passed, " + result.FailCount + " failed, "
                    + result.SkipCount + " skipped (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ")";
                m_Lines.Insert(0, summary);
                try
                {
                    File.WriteAllLines(m_Path, m_Lines.ToArray());
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Jessica] Could not write " + m_Path + ": " + e.Message);
                }
                if (result.FailCount == 0) Debug.Log("[Jessica] " + summary);
                else Debug.LogError("[Jessica] " + summary + ". See Window > General > Test Runner.");
                m_Api.UnregisterCallbacks(this);
            }
        }
    }
}
