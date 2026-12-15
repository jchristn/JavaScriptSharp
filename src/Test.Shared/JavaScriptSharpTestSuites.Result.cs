namespace Test.Shared
{
    using System;
    using JavaScriptSharp;
    using Touchstone.Core;

    public static partial class JavaScriptSharpTestSuites
    {
        private static TestSuiteDescriptor BuildResultSuite()
        {
            string suiteId = "JavaScriptResult";

            return new TestSuiteDescriptor(
                suiteId,
                "JavaScriptResult defaults and property mutability",
                new[]
                {
                    SyncCase(suiteId, "Defaults", "JavaScriptResult exposes the expected defaults", TestResultDefaults),
                    SyncCase(suiteId, "UniqueGuids", "JavaScriptResult assigns a unique GUID per instance", TestResultUniqueGuids),
                    SyncCase(suiteId, "PropertyRoundTrip", "JavaScriptResult properties round-trip assigned values", TestResultRoundTrip)
                });
        }

        private static void TestResultDefaults()
        {
            JavaScriptResult result = new JavaScriptResult();

            AssertFalse(result.GUID == Guid.Empty, "default GUID should not be empty");
            AssertTrue(result.Success, "default Success should be true");
            AssertNull(result.Data, "default Data");
            AssertNull(result.ConsoleOutput, "default ConsoleOutput");
            AssertNull(result.ErrorOutput, "default ErrorOutput");
            AssertEqual(0, result.Result, "default Result");
            AssertNull(result.Exception, "default Exception");
        }

        private static void TestResultUniqueGuids()
        {
            JavaScriptResult first = new JavaScriptResult();
            JavaScriptResult second = new JavaScriptResult();

            AssertFalse(first.GUID == second.GUID, "two JavaScriptResult instances should have distinct GUIDs");
        }

        private static void TestResultRoundTrip()
        {
            Guid guid = Guid.NewGuid();
            Exception exception = new InvalidOperationException("boom");

            JavaScriptResult result = new JavaScriptResult
            {
                GUID = guid,
                Success = false,
                Data = "{\"k\":\"v\"}",
                ConsoleOutput = "console",
                ErrorOutput = "error",
                Result = 7,
                Exception = exception
            };

            AssertTrue(result.GUID == guid, "GUID round-trip");
            AssertFalse(result.Success, "Success round-trip");
            AssertEqual("{\"k\":\"v\"}", result.Data, "Data round-trip");
            AssertEqual("console", result.ConsoleOutput, "ConsoleOutput round-trip");
            AssertEqual("error", result.ErrorOutput, "ErrorOutput round-trip");
            AssertEqual(7, result.Result, "Result round-trip");
            AssertTrue(Object.ReferenceEquals(exception, result.Exception), "Exception round-trip");
        }
    }
}
