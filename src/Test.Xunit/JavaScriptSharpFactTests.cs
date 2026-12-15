namespace Test.Xunit
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Test.Shared;
    using Touchstone.Core;
    using Touchstone.Xunit2Adapter;
    using Xunit;

    /// <summary>
    /// xUnit host for all shared JavaScriptSharp Touchstone suites.
    /// </summary>
    public sealed class JavaScriptSharpFactTests : TouchstoneXunit2FactBase
    {
        /// <summary>
        /// Shared JavaScriptSharp test suites.
        /// </summary>
        protected override IReadOnlyList<TestSuiteDescriptor> Suites
        {
            get
            {
                return JavaScriptSharpTestSuites.All;
            }
        }

        /// <summary>
        /// Execute every shared JavaScriptSharp descriptor through the Touchstone xUnit adapter.
        /// </summary>
        /// <returns>Task.</returns>
        [Fact]
        public async Task RunAll()
        {
            await RunAllAsync();
        }
    }
}
