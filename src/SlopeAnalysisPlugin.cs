
using System;
using System.Runtime.InteropServices;
using Rhino;
using Rhino.PlugIns;
using Rhino.UI;

namespace SlopeAnalysis
{
    [Guid("8B5E21D4-9C73-4A61-A2F8-6D30B7E91542")]
    public class SlopeAnalysisPlugin : PlugIn
    {
        public static SlopeAnalysisPlugin Instance
        {
            get;
            private set;
        }

        public SlopeAnalysisPlugin()
        {
            Instance = this;
        }

        protected override LoadReturnCode OnLoad(
            ref string errorMessage)
        {
            try
            {
                Panels.RegisterPanel(
                    this,
                    typeof(SlopeAnalysisPanel),
                    "Slope Analysis",
                    null
                );

                RhinoApp.WriteLine(
                    "Slope Analysis panel registered."
                );

                return LoadReturnCode.Success;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;

                return LoadReturnCode.ErrorShowDialog;
            }
        }
    }
}
