using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace SlopeAnalysis
{
    public class SlopeAnalysisCommand : Command
    {
        public override string EnglishName
        {
            get { return "SlopeAnalysis"; }
        }

        protected override Result RunCommand(
            RhinoDoc doc,
            RunMode mode)
        {
            GetObject go = new GetObject();

            go.SetCommandPrompt(
                "Eğim analizi yapılacak yüzeyi seçin");

            go.GeometryFilter =
                ObjectType.Surface | ObjectType.PolysrfFilter;

            go.SubObjectSelect = false;

            go.Get();

            if (go.CommandResult() != Result.Success)
                return go.CommandResult();

            ObjRef objRef = go.Object(0);
            Brep brep = objRef.Brep();

            if (brep == null)
            {
                RhinoApp.WriteLine(
                    "Secilen nesne gecerli bir Brep degil.");
                return Result.Failure;
            }

            RhinoApp.WriteLine(
                "SlopeAnalysis plug-in basariyla calisti!");

            RhinoApp.WriteLine(
                "Secilen yuzey: " + brep.Faces.Count + " face");

            return Result.Success;
        }
    }
}
