
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Eto.Forms;
using Eto.Drawing;
using Rhino;
using Rhino.UI;

namespace SlopeAnalysis
{
    [Guid("D7A41C82-63B9-4E15-A027-9F31C8B56210")]
    public class SlopeAnalysisPanel : Panel
    {
        private TextBox gridSizeBox;
        private Button updateButton;
        private Button selectSurfaceButton;
        private Label statusLabel;

        public SlopeAnalysisPanel()
        {
            Padding = new Padding(15);

            Label title = new Label
            {
                Text = "SLOPE ANALYSIS",
                Font = new Font(SystemFont.Bold, 14)
            };

            Label gridLabel = new Label
            {
                Text = "Grid Cell Size (mm)"
            };

            gridSizeBox = new TextBox
            {
                Text = SlopeAnalysisSettings.CellSize.ToString(
                    CultureInfo.InvariantCulture)
            };

            selectSurfaceButton = new Button
            {
                Text = "Select Terrain"
            };

            updateButton = new Button
            {
                Text = "Update Analysis"
            };

            statusLabel = new Label
            {
                Text = "Select a terrain to begin."
            };

            selectSurfaceButton.Click += (sender, e) =>
            {
                RhinoApp.RunScript("_SlopeAnalysis", false);
            };

            updateButton.Click += UpdateAnalysis;

            StackLayout layout = new StackLayout
            {
                Orientation = Orientation.Vertical,
                Spacing = 10,
                Items =
                {
                    title,
                    new StackLayoutItem(gridLabel),
                    new StackLayoutItem(gridSizeBox),
                    new StackLayoutItem(selectSurfaceButton),
                    new StackLayoutItem(updateButton),
                    new StackLayoutItem(statusLabel)
                }
            };

            Content = layout;
        }

        private void UpdateAnalysis(object sender, EventArgs e)
        {
            double cellSize;

            if (!double.TryParse(
                gridSizeBox.Text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out cellSize) ||
                cellSize <= 0 ||
                double.IsNaN(cellSize) ||
                double.IsInfinity(cellSize))
            {
                statusLabel.Text = "Enter a valid grid size.";
                return;
            }

            RhinoDoc doc = RhinoDoc.ActiveDoc;

            if (doc == null)
            {
                statusLabel.Text = "No active document.";
                return;
            }

            if (SlopeAnalysisCommand.SelectedSurface == null)
            {
                statusLabel.Text = "Select a terrain first.";
                return;
            }

            updateButton.Enabled = false;
            statusLabel.Text = "Calculating...";

            try
            {
                bool success = SlopeAnalysisCommand.Reanalyze(
                    doc,
                    cellSize
                );

                statusLabel.Text = success
                    ? "Analysis updated successfully."
                    : "Analysis failed. Check Rhino command line.";
            }
            catch (Exception ex)
            {
                statusLabel.Text = "Error: " + ex.Message;
                RhinoApp.WriteLine(ex.ToString());
            }
            finally
            {
                updateButton.Enabled = true;
            }
        }
    }
}
