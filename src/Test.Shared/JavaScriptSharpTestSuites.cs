namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;

    /// <summary>
    /// Shared Touchstone test suites for JavaScriptSharp.  These descriptors are the single source of truth
    /// exercised by the console runner (Test.Automated), the xUnit adapter (Test.Xunit), and the NUnit
    /// adapter (Test.Nunit).
    /// </summary>
    public static partial class JavaScriptSharpTestSuites
    {
        internal const string NoNodeReason =
            "No Node.js executable was located. Set JAVASCRIPTSHARP_TEST_NODE or ensure node is on PATH to run this test.";

        internal const string NoNpmReason =
            "No npm command was located. Set JAVASCRIPTSHARP_TEST_NPM or ensure npm is on PATH to run this test.";

        /// <summary>
        /// All JavaScriptSharp test suites created from the current active settings.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                JavaScriptSharpTestSettings settings = JavaScriptSharpTestSettings.Current;

                return new List<TestSuiteDescriptor>
                {
                    BuildEnvironmentSuite(),
                    BuildResultSuite(),
                    BuildLoggingSuite(),
                    BuildRunnerGuardSuite(),
                    BuildExecutionSuite(settings),
                    BuildWorkerSuite(settings),
                    BuildErrorHandlingSuite(settings),
                    BuildPackageSuite(settings)
                };
            }
        }

        private static TestCaseDescriptor Case(
            string suiteId,
            string caseId,
            string displayName,
            Func<CancellationToken, Task> executeAsync)
        {
            return new TestCaseDescriptor(suiteId, caseId, displayName, executeAsync);
        }

        private static TestCaseDescriptor SyncCase(
            string suiteId,
            string caseId,
            string displayName,
            Action execute)
        {
            return new TestCaseDescriptor(
                suiteId,
                caseId,
                displayName,
                _ =>
                {
                    execute();
                    return Task.CompletedTask;
                });
        }

        private static TestCaseDescriptor SkipCase(
            string suiteId,
            string caseId,
            string displayName,
            string skipReason)
        {
            return new TestCaseDescriptor(
                suiteId,
                caseId,
                displayName,
                _ => Task.CompletedTask,
                skipReason: skipReason);
        }
    }
}
