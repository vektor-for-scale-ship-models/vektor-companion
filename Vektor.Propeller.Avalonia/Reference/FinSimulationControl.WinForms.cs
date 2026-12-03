using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.ComponentModel;
using System.IO;

namespace VspWidget
{
    [DefaultProperty("FinImage")]
    [Designer("System.Windows.Forms.Design.ControlDesigner, System.Design")]
    public class FinSimulationControl : UserControl
    {
        private const int DefaultRadius = 100;
        private const int DefaultNumPoints = 5;
        private const float DefaultScalefactor = 0.2f;
        private const int DefaultAnimSpeed = 2;
        private const int DefaultForceLength = 50;
        private const bool DefaultDirectionCW = true;
        private const int DefaultRodX = 1500;
        private const int DefaultRodY = 1500;
        private const int DefaultLimiterRadius = 10;
        private const bool DefaultShowDebug = false;

        private float angle = -(float)(Math.PI / 2);
        private Point virtualCenter;
        private System.Windows.Forms.Timer timer;
        private Image finImage;
        private Font font = new Font("Arial", 10);

        [DefaultValue(DefaultLimiterRadius)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int LimiterRadius { get; set; } = DefaultLimiterRadius;

        [DefaultValue(DefaultRodX)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int RodX { get; set; } = DefaultRodX;

        [DefaultValue(DefaultRodY)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int RodY { get; set; } = DefaultRodY;

        // Customizable properties with serialization attributes
        [DefaultValue(DefaultRadius)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Radius { get; set; } = DefaultRadius;

        [DefaultValue(DefaultScalefactor)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public float FinScaleFactor { get; set; } = DefaultScalefactor;

        [DefaultValue(DefaultAnimSpeed)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int AnimSpeed { get; set; } = DefaultAnimSpeed;

        [DefaultValue(DefaultShowDebug)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool ShowDebug { get; set; } = DefaultShowDebug;

        [DefaultValue(DefaultDirectionCW)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool DirectionCW { get; set; } = DefaultDirectionCW;

        [DefaultValue(DefaultForceLength)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int ForceLength { get; set; } = DefaultForceLength;

        [DefaultValue(DefaultNumPoints)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int NumPoints { get; set; } = DefaultNumPoints;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Image FinImage
        {
            get => finImage;
            set
            {
                finImage = value;
                Invalidate(); // Redraw on image change
            }
        }

        public FinSimulationControl()
        {
            // Setting size of the control to ensure it's visible
            //this.Size = new Size(300, 300);
            this.BackColor = Color.Black;

            this.Resize += (s, e) => AdjustSizeToSquare();
            this.ParentChanged += (s, e) => AdjustSizeToSquare(); // Adjust when added to a parent

            // Initialize center point
            virtualCenter = new Point(this.Width / 2, this.Height / 2);


            // Enable double buffering for smoother drawing
            this.DoubleBuffered = true;
            typeof(UserControl).InvokeMember("DoubleBuffered",
                BindingFlags.SetProperty | BindingFlags.Instance | BindingFlags.NonPublic,
                null, this, new object[] { true });

            // Initialize center point
            virtualCenter = new Point(this.Width / 2, this.Height / 2);

            // Load the fin image from the application's directory
            string resourcePath = "VspWidget.fin.png"; // Use correct namespace + filename
            finImage = LoadEmbeddedImage(resourcePath);

            if (finImage == null)
            {
                MessageBox.Show("Error: Embedded image 'fin.png' not found.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            // Subscribe to Paint event
            this.Paint += FinSimulationControl_Paint;

            // Initialize and start the animation timer
            timer = new System.Windows.Forms.Timer
            {
                Interval = 33 // 30 frames per second
            };
            timer.Tick += Timer_Tick;
            timer.Start();

            // Handle key events for control movement
            this.PreviewKeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down || e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
                    e.IsInputKey = true;
            };

            // Force an initial repaint
            this.Invalidate();
        }

        private Image LoadEmbeddedImage(string resourceName)
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream != null)
                {
                    return Image.FromStream(stream);
                }
            }
            return null; // Handle missing resource gracefully
        }


        private void AdjustSizeToSquare()
        {
            if (this.Parent != null)
            {
                // Get the maximum possible square size
                int squareSize = Math.Min(this.Parent.ClientSize.Width, this.Parent.ClientSize.Height);

                // Apply new size
                this.Size = new Size(squareSize, squareSize);

                // Center the control inside the parent
                this.Location = new Point(
                    (this.Parent.ClientSize.Width - squareSize) / 2,
                    (this.Parent.ClientSize.Height - squareSize) / 2
                );
            }
        }


        private void Timer_Tick(object sender, EventArgs e)
        {
            float floatAnimSpeed = AnimSpeed / 100.0f;
            angle += DirectionCW ? floatAnimSpeed : -floatAnimSpeed;
            Invalidate();
        }

        private void FinSimulationControl_Paint(object sender, PaintEventArgs e)
        {
            // Debugging MessageBox here to see if Paint event is triggered



            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Black);

            Point center = new Point(this.Width / 2, this.Height / 2);

            // Debugging: Show where the center point is located

            // Draw center point
            g.FillEllipse(Brushes.White, center.X - 2, center.Y - 2, 5, 5);

            for (int i = 0; i < NumPoints; i++)
            {
                float pointAngle = angle + (float)(2 * Math.PI / NumPoints * i);
                int x = (int)(center.X + Radius * Math.Cos(pointAngle));
                int y = (int)(center.Y + Radius * Math.Sin(pointAngle));

                int limiterRadius = LimiterRadius;

                // Map RodX and RodY to the range [0, LimiterRadius]
                int offsetX = (int)(((RodX - 1000) / 1000.0) * limiterRadius);
                int offsetY = (int)(((RodY - 1000) / 1000.0) * limiterRadius);

                // Set virtual center relative to the main center
                virtualCenter.X = center.X + offsetX - (limiterRadius / 2);
                virtualCenter.Y = center.Y + offsetY - (limiterRadius / 2);


                
                g.DrawEllipse(new Pen(Color.White, 2), center.X - limiterRadius, center.Y - limiterRadius, limiterRadius * 2, limiterRadius * 2);

                // Draw the reference circle around the fin (radius + 10px)
                int circleRadius = Radius + 10;
                g.DrawEllipse(new Pen(Color.White, 2), center.X - circleRadius, center.Y - circleRadius, circleRadius * 2, circleRadius * 2);

                // Draw center point
                g.FillEllipse(Brushes.White, virtualCenter.X - 2, virtualCenter.Y - 2, 5, 5);

                // Debugging: Show position of points

                // Calculate angles
                float lineAngle = (float)Math.Atan2(y - virtualCenter.Y, x - virtualCenter.X);
                float standardAngle = (float)Math.Atan2(y - center.Y, x - center.Y);
                float deviationAngle = standardAngle - lineAngle;

                // Normalize deviation angle to between -180° and 180°
                if (deviationAngle > Math.PI) deviationAngle -= 2 * (float)Math.PI;
                else if (deviationAngle < -Math.PI) deviationAngle += 2 * (float)Math.PI;

                // Draw gray connection line
                g.DrawLine(new Pen(Color.DarkGray, 2), virtualCenter, new Point(x, y));

                // Rotate and draw fin image
                if (finImage != null)
                {
                    using (Image rotatedImage = RotateImage(finImage, lineAngle * 180 / (float)Math.PI - 90, FinScaleFactor))
                    {
                        g.DrawImage(rotatedImage, x - rotatedImage.Width / 2, y - rotatedImage.Height / 2);
                    }
                }

                if (ShowDebug)
                {
                    // Draw angle text
                    string angleText = $"ANG={lineAngle * 180 / Math.PI:F2} THR={deviationAngle * 180 / Math.PI:F2}";
                    g.DrawString(angleText, font, Brushes.White, x + 10, y);
                }
                

                // Deviation line length (scaled)
                float deviationLineLength = deviationAngle * ForceLength;

                // Clamp deviationLineLength to a reasonable max value
                if (deviationLineLength > 100 + ForceLength)
                {
                    deviationLineLength = 100 + ForceLength; // Cap the maximum length of the deviation line
                }

                float deviationLineAngle;

                // Draw the deviation line if it's within a reasonable range
                if (deviationLineLength < 100 + ForceLength) 
                {
                    // Calculate the global angle of the deviation line (90 degrees CCW)
                    if (DirectionCW)
                    {
                        deviationLineAngle = lineAngle - (float)(Math.PI); // 90 degrees CCW
                    }
                    else
                    {
                        deviationLineAngle = lineAngle; // 90 degrees CCW
                    }


                    // Calculate the end point for the deviation line
                    Point deviationEnd = new Point(
                        x + (int)(deviationLineLength * Math.Cos(deviationLineAngle)),
                        y + (int)(deviationLineLength * Math.Sin(deviationLineAngle))
                    );

                    g.DrawLine(new Pen(Color.Red, 2), new Point(x, y), deviationEnd);
                }
            }
        }


        // Rotate and scale the image
        private static Image RotateImage(Image image, float angle, float scaleFactor)
        {
            int width = image.Width;
            int height = image.Height;

            double radians = angle * Math.PI / 180.0;
            int newWidth = (int)(Math.Abs(width * Math.Cos(radians)) + Math.Abs(height * Math.Sin(radians)));
            int newHeight = (int)(Math.Abs(width * Math.Sin(radians)) + Math.Abs(height * Math.Cos(radians)));

            Bitmap rotatedBitmap = new Bitmap(newWidth, newHeight);
            using (Graphics g = Graphics.FromImage(rotatedBitmap))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(newWidth / 2f, newHeight / 2f);
                g.RotateTransform(angle);
                g.TranslateTransform(-width / 2f, -height / 2f);
                g.DrawImage(image, 0, 0);
            }

            // Scale the rotated image
            int scaledWidth = (int)(newWidth * scaleFactor);
            int scaledHeight = (int)(newHeight * scaleFactor);

            Bitmap scaledBitmap = new Bitmap(scaledWidth, scaledHeight);
            using (Graphics g = Graphics.FromImage(scaledBitmap))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawImage(rotatedBitmap, 0, 0, scaledWidth, scaledHeight);
            }

            return scaledBitmap;
        }
    }
}
