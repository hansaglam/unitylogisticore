using System;
using LogistiCore.Map;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The big Jobs screen starts from the trucks since 26 Dec (<see cref="MapJobsBoard"/>). This test is about the list
    /// and the detail, which stay for the past jobs, the small panel and until the fleet has been read.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
    public sealed class JobsListScreenAttribute : Attribute, ITestAction
    {
        public ActionTargets Targets => ActionTargets.Test;

        public void BeforeTest(ITest test)
        {
            MapJobsView.BoardOff = true;
        }

        public void AfterTest(ITest test)
        {
            MapJobsView.BoardOff = false;
        }
    }
}
