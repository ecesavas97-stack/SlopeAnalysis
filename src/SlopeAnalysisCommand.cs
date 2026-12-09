
using System;
using System.Collections.Generic;
using System.Drawing;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace SlopeAnalysis
{
    public class SlopeAnalysisCommand : Command
    {
        public override string EnglishName
        {
            get { return "SlopeAnalysis"; }
        }

        private static Color LerpColor(Color c1, Color c2, double u)
        {
            u = Math.Max(0.0, Math.Min(1.0, u));

            int r = (int)Math.Round(c1.R * (1-u) + c2.R * u);
            int g = (int)Math.Round(c1.G * (1-u) + c2.G * u);
            int b = (int)Math.Round(c1.B * (1-u) + c2.B * u);

            return Color.FromArgb(r, g, b);
        }

        private static Color Gradient(double t)
        {
            Color[] colors = {
                Color.FromArgb(150,220,255),
                Color.FromArgb(45,115,235),
                Color.FromArgb(250,225,60),
                Color.FromArgb(245,130,35),
                Color.FromArgb(225,35,35)
            };

            t = Math.Max(0.0, Math.Min(1.0, t));

            double position = t * 4.0;
            int index = Math.Min(3, (int)position);

            return LerpColor(
                colors[index],
                colors[index+1],
                position-index
            );
        }

        protected override Result RunCommand(
            RhinoDoc doc,
            RunMode mode)
        {
            GetObject go = new GetObject();

            go.SetCommandPrompt(
                "Select surface for slope analysis");

            go.GeometryFilter =
                ObjectType.Surface | ObjectType.PolysrfFilter;

            go.SubObjectSelect = false;
            go.Get();

            if (go.CommandResult() != Result.Success)
                return go.CommandResult();

            Brep brep = go.Object(0).Brep();

            if (brep == null)
                return Result.Failure;

            BoundingBox bbox = brep.GetBoundingBox(true);

            if (!bbox.IsValid)
                return Result.Failure;

            double minX = bbox.Min.X;
            double maxX = bbox.Max.X;
            double minY = bbox.Min.Y;
            double maxY = bbox.Max.Y;
            double maxZ = bbox.Max.Z + 100.0;

            double spanX = maxX - minX;
            double spanY = maxY - minY;

            double maxSpan = Math.Max(
                Math.Max(spanX, spanY), 1e-6);

            int maxCells = 110;

            double cellSize = maxSpan / maxCells;

            int nx = Math.Max(1,
                (int)Math.Ceiling(spanX / cellSize));

            int ny = Math.Max(1,
                (int)Math.Ceiling(spanY / cellSize));

            Point3d[,] grid = new Point3d[nx+1,ny+1];
            bool[,] valid = new bool[nx+1,ny+1];

            List<Point3d> rawPoints = new List<Point3d>();

            for (int i=0; i<=nx; i++)
            {
                for (int j=0; j<=ny; j++)
                {
                    double x = minX + i*cellSize;
                    double y = minY + j*cellSize;

                    rawPoints.Add(
                        new Point3d(x,y,maxZ));
                }
            }

            Point3d[] projected =
                Intersection.ProjectPointsToBreps(
                    new Brep[] { brep },
                    rawPoints,
                    new Vector3d(0,0,-1),
                    0.01
                );

            if (projected != null)
            {
                double tolerance =
                    Math.Max(cellSize*0.25,0.02);

                foreach (Point3d p in projected)
                {
                    if (!p.IsValid)
                        continue;

                    int i = (int)Math.Round(
                        (p.X-minX)/cellSize);

                    int j = (int)Math.Round(
                        (p.Y-minY)/cellSize);

                    if (i<0 || i>nx || j<0 || j>ny)
                        continue;

                    double gx = minX+i*cellSize;
                    double gy = minY+j*cellSize;

                    if (Math.Abs(p.X-gx)<=tolerance &&
                        Math.Abs(p.Y-gy)<=tolerance)
                    {
                        if (!valid[i,j] ||
                            p.Z>grid[i,j].Z)
                        {
                            grid[i,j] = p;
                            valid[i,j] = true;
                        }
                    }
                }
            }

            var cells =
                new List<Tuple<Point3d,Point3d,Point3d,Point3d,double>>();

            for (int i=0; i<nx; i++)
            {
                for (int j=0; j<ny; j++)
                {
                    if (!valid[i,j] ||
                        !valid[i+1,j] ||
                        !valid[i+1,j+1] ||
                        !valid[i,j+1])
                        continue;

                    Point3d p00 = grid[i,j];
                    Point3d p10 = grid[i+1,j];
                    Point3d p11 = grid[i+1,j+1];
                    Point3d p01 = grid[i,j+1];

                    double gradX = 0.5 * (
                        ((p10.Z-p00.Z)/cellSize)*100.0 +
                        ((p11.Z-p01.Z)/cellSize)*100.0
                    );

                    double gradY = 0.5 * (
                        ((p01.Z-p00.Z)/cellSize)*100.0 +
                        ((p11.Z-p10.Z)/cellSize)*100.0
                    );

                    double value =
                        gradX*gradX + gradY*gradY;

                    if (Double.IsNaN(value) ||
                        Double.IsInfinity(value) ||
                        value<0)
                        continue;

                    double slope = Math.Sqrt(value);

                    if (!Double.IsNaN(slope) &&
                        !Double.IsInfinity(slope))
                    {
                        cells.Add(Tuple.Create(
                            p00,p10,p11,p01,slope));
                    }
                }
            }

            if (cells.Count == 0)
            {
                RhinoApp.WriteLine(
                    "No valid grid cells found.");
                return Result.Failure;
            }

            List<double> slopes = new List<double>();

            foreach (var c in cells)
                slopes.Add(c.Item5);

            slopes.Sort();

            double minS = slopes[0];

            int p80Index = Math.Min(
                slopes.Count-1,
                (int)(0.80*(slopes.Count-1)));

            double maxS = Math.Max(
                slopes[p80Index],minS+1e-6);

            Mesh mesh = new Mesh();

            foreach (var c in cells)
            {
                double t = (c.Item5-minS)/(maxS-minS);

                Color color = Gradient(t);

                int a = mesh.Vertices.Add(c.Item1);
                int b = mesh.Vertices.Add(c.Item2);
                int d = mesh.Vertices.Add(c.Item3);
                int e = mesh.Vertices.Add(c.Item4);

                mesh.VertexColors.Add(color);
                mesh.VertexColors.Add(color);
                mesh.VertexColors.Add(color);
                mesh.VertexColors.Add(color);

                mesh.Faces.AddFace(a,b,d,e);
            }

            mesh.Normals.ComputeNormals();
            mesh.Compact();

            string layerName = "Egim_5Renk_Analiz";


string layerName = "Egim_5Renk_Analiz";

Layer existingLayer = doc.Layers.FindName(layerName);

int layerIndex;

if (existingLayer == null)
{
    Layer layer = new Layer();
    layer.Name = layerName;

    layerIndex = doc.Layers.Add(layer);
}
else
{
    layerIndex = existingLayer.Index;
}

if (layerIndex < 0)
    return Result.Failure;

ObjectAttributes attributes = new ObjectAttributes();
attributes.LayerIndex = layerIndex;

Guid meshId = doc.Objects.AddMesh(mesh, attributes);


            if (layerIndex < 0)
                return Result.Failure;

            ObjectAttributes attributes =
                new ObjectAttributes();

            attributes.LayerIndex = layerIndex;

            Guid meshId = doc.Objects.AddMesh(
                mesh,attributes);

            if (meshId == Guid.Empty)
                return Result.Failure;

            doc.Views.Redraw();

            RhinoApp.WriteLine(
                "Slope analysis completed!");

            RhinoApp.WriteLine(
                "Cells: " + cells.Count);

            RhinoApp.WriteLine(
                "Minimum slope: " + minS.ToString("F2") + "%");

            RhinoApp.WriteLine(
                "80th percentile: " + maxS.ToString("F2") + "%");

            RhinoApp.WriteLine(
                "Maximum slope: " + slopes[slopes.Count-1].ToString("F2") + "%");

            return Result.Success;
        }
    }
}
