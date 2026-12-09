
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
        public static Guid LastMeshId = Guid.Empty;

        public static Brep SelectedSurface { get; private set; }

        public override string EnglishName
        {
            get { return "SlopeAnalysis"; }
        }

        private static Color LerpColor(Color c1, Color c2, double u)
        {
            u = Math.Max(0.0, Math.Min(1.0, u));

            int r = (int)Math.Round(c1.R * (1.0 - u) + c2.R * u);
            int g = (int)Math.Round(c1.G * (1.0 - u) + c2.G * u);
            int b = (int)Math.Round(c1.B * (1.0 - u) + c2.B * u);

            return Color.FromArgb(r, g, b);
        }

        private static Color Gradient(double t)
        {
            Color[] colors =
            {
                Color.FromArgb(150, 220, 255),
                Color.FromArgb(45, 115, 235),
                Color.FromArgb(250, 225, 60),
                Color.FromArgb(245, 130, 35),
                Color.FromArgb(225, 35, 35)
            };

            t = Math.Max(0.0, Math.Min(1.0, t));

            double position = t * 4.0;
            int index = Math.Min(3, (int)position);

            return LerpColor(
                colors[index],
                colors[index + 1],
                position - index
            );
        }

        protected override Result RunCommand(
            RhinoDoc doc,
            RunMode mode)
        {
            GetObject go = new GetObject();

            go.SetCommandPrompt(
                "Select terrain surface for slope analysis");

            go.GeometryFilter =
                ObjectType.Surface | ObjectType.PolysrfFilter;

            go.SubObjectSelect = false;
            go.Get();

            if (go.CommandResult() != Result.Success)
                return go.CommandResult();

            Brep brep = go.Object(0).Brep();

            if (brep == null)
                return Result.Failure;

            SelectedSurface = brep.DuplicateBrep();

            if (SelectedSurface == null)
                return Result.Failure;

            bool success = Analyze(
                doc,
                SelectedSurface,
                SlopeAnalysisSettings.CellSize
            );

            return success ? Result.Success : Result.Failure;
        }

        public static bool Reanalyze(
            RhinoDoc doc,
            double cellSize)
        {
            if (doc == null || SelectedSurface == null)
                return false;

            SlopeAnalysisSettings.CellSize = cellSize;

            return Analyze(doc, SelectedSurface, cellSize);
        }

        private static bool Analyze(
            RhinoDoc doc,
            Brep brep,
            double cellSize)
        {
            if (doc == null || brep == null ||
                cellSize <= 0 ||
                double.IsNaN(cellSize) ||
                double.IsInfinity(cellSize))
                return false;

            BoundingBox bbox = brep.GetBoundingBox(true);

            if (!bbox.IsValid)
                return false;

            double minX = bbox.Min.X;
            double maxX = bbox.Max.X;
            double minY = bbox.Min.Y;
            double maxY = bbox.Max.Y;
            double maxZ = bbox.Max.Z + 100.0;

            double spanX = maxX - minX;
            double spanY = maxY - minY;

            if (spanX <= 0 || spanY <= 0)
                return false;

            int nx = Math.Max(
                1, (int)Math.Ceiling(spanX / cellSize));

            int ny = Math.Max(
                1, (int)Math.Ceiling(spanY / cellSize));

            // Protect against excessively large grids.
            if (nx > 2000 || ny > 2000 ||
                (long)(nx + 1) * (ny + 1) > 2000000)
            {
                RhinoApp.WriteLine(
                    "Grid is too dense. Increase cell size.");

                return false;
            }

            Point3d[,] grid = new Point3d[nx + 1, ny + 1];
            bool[,] valid = new bool[nx + 1, ny + 1];

            List<Point3d> rawPoints = new List<Point3d>();

            for (int i = 0; i <= nx; i++)
            {
                for (int j = 0; j <= ny; j++)
                {
                    double x = minX + i * cellSize;
                    double y = minY + j * cellSize;

                    rawPoints.Add(
                        new Point3d(x, y, maxZ));
                }
            }

            Point3d[] projected =
                Intersection.ProjectPointsToBreps(
                    new Brep[] { brep },
                    rawPoints,
                    new Vector3d(0, 0, -1),
                    0.01
                );

            if (projected != null)
            {
                double tolerance = Math.Max(
                    cellSize * 0.25, 0.02);

                foreach (Point3d p in projected)
                {
                    if (!p.IsValid)
                        continue;

                    int i = (int)Math.Round(
                        (p.X - minX) / cellSize);

                    int j = (int)Math.Round(
                        (p.Y - minY) / cellSize);

                    if (i < 0 || i > nx ||
                        j < 0 || j > ny)
                        continue;

                    double gx = minX + i * cellSize;
                    double gy = minY + j * cellSize;

                    if (Math.Abs(p.X - gx) <= tolerance &&
                        Math.Abs(p.Y - gy) <= tolerance)
                    {
                        if (!valid[i, j] ||
                            p.Z > grid[i, j].Z)
                        {
                            grid[i, j] = p;
                            valid[i, j] = true;
                        }
                    }
                }
            }

            var cells =
                new List<Tuple<Point3d, Point3d,
                Point3d, Point3d, double>>();

            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < ny; j++)
                {
                    if (!valid[i, j] ||
                        !valid[i + 1, j] ||
                        !valid[i + 1, j + 1] ||
                        !valid[i, j + 1])
                        continue;

                    Point3d p00 = grid[i, j];
                    Point3d p10 = grid[i + 1, j];
                    Point3d p11 = grid[i + 1, j + 1];
                    Point3d p01 = grid[i, j + 1];

                    double gradX = 0.5 * (
                        ((p10.Z - p00.Z) / cellSize) * 100.0 +
                        ((p11.Z - p01.Z) / cellSize) * 100.0
                    );

                    double gradY = 0.5 * (
                        ((p01.Z - p00.Z) / cellSize) * 100.0 +
                        ((p11.Z - p10.Z) / cellSize) * 100.0
                    );

                    double slopeValue =
                        gradX * gradX + gradY * gradY;

                    if (double.IsNaN(slopeValue) ||
                        double.IsInfinity(slopeValue))
                        continue;

                    double slope = Math.Sqrt(slopeValue);

                    cells.Add(Tuple.Create(
                        p00, p10, p11, p01, slope));
                }
            }

            if (cells.Count == 0)
            {
                RhinoApp.WriteLine(
                    "No valid grid cells found.");

                return false;
            }

            List<double> slopes = new List<double>();

            foreach (var cell in cells)
                slopes.Add(cell.Item5);

            slopes.Sort();

            double minS = slopes[0];

            int p80Index = Math.Min(
                slopes.Count - 1,
                (int)(0.80 * (slopes.Count - 1)));

            double maxS = Math.Max(
                slopes[p80Index],
                minS + 1e-6);

            Mesh mesh = new Mesh();

            foreach (var cell in cells)
            {
                double t =
                    (cell.Item5 - minS) / (maxS - minS);

                Color color = Gradient(t);

                int a = mesh.Vertices.Add(cell.Item1);
                int b = mesh.Vertices.Add(cell.Item2);
                int c = mesh.Vertices.Add(cell.Item3);
                int d = mesh.Vertices.Add(cell.Item4);

                mesh.VertexColors.Add(color);
                mesh.VertexColors.Add(color);
                mesh.VertexColors.Add(color);
                mesh.VertexColors.Add(color);

                mesh.Faces.AddFace(a, b, c, d);
            }

            mesh.Normals.ComputeNormals();
            mesh.Compact();

            const string layerName = "Egim_5Renk_Analiz";

            Layer existingLayer =
                doc.Layers.FindName(layerName);

            int layerIndex;

            if (existingLayer == null)
            {
                Layer newLayer = new Layer();
                newLayer.Name = layerName;

                layerIndex = doc.Layers.Add(newLayer);
            }
            else
            {
                layerIndex = existingLayer.Index;
            }

            if (layerIndex < 0)
                return false;

            ObjectAttributes attributes =
                new ObjectAttributes();

            attributes.LayerIndex = layerIndex;

            // Create the new mesh before deleting the old one.
            Guid newMeshId =
                doc.Objects.AddMesh(mesh, attributes);

            if (newMeshId == Guid.Empty)
                return false;

            // Replace the previous analysis mesh.
            if (LastMeshId != Guid.Empty)
            {
                doc.Objects.Delete(LastMeshId, true);
            }

            LastMeshId = newMeshId;

            doc.Views.Redraw();

            RhinoApp.WriteLine(
                "Slope analysis completed!");

            RhinoApp.WriteLine(
                "Grid cells: " + cells.Count);

            RhinoApp.WriteLine(
                "Minimum slope: " + minS.ToString("F2") + "%");

            RhinoApp.WriteLine(
                "P80 slope: " + maxS.ToString("F2") + "%");

            RhinoApp.WriteLine(
                "Maximum slope: " +
                slopes[slopes.Count - 1].ToString("F2") + "%");

            return true;
        }
    }
}
