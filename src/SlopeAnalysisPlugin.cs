using System;
using System.Runtime.InteropServices;
using Rhino.PlugIns;

namespace SlopeAnalysis
{
    [Guid("8B5E21D4-9C73-4A61-A2F8-6D30B7E91542")]
    public class SlopeAnalysisPlugin : PlugIn
    {
        public static SlopeAnalysisPlugin Instance { get; private set; }

        public SlopeAnalysisPlugin()
        {
            Instance = this;
        }
    }
}
