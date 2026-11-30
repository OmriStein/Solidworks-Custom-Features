using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace MfgChamfer
{
    // The values box of the DIN 509 page: a cross section of the undercut on the left (drawn from the same profile the cut uses)
    // and the standard's parameters with their values on the right. Hosted in the PropertyManager page as a window control.
    public class Din509ValuesView : UserControl
    {
        public event Action<string, double> ValueEdited;   // parameter name, new value in mm

        static readonly string[] Names = { "r", "t1", "t2", "f", "g", "shaft flank", "wall flank" };
        const int Rows = 7, RowH = 26, RightW = 124;
        readonly Label[] labels = new Label[Rows];
        readonly TextBox[] boxes = new TextBox[Rows];
        readonly double[] shown = new double[Rows];        // values (mm, degrees) as last put into the boxes
        char form = 'F';
        double r = 0.0008, t1 = 0.0003, t2 = 0.0002, f = 0.0025, fOut = 0.0025, g = 0.002, shaftDeg = 15, wallDeg = 8;   // metres
        bool custom, setting;

        public int RowsHeight { get { return Rows * RowH + 8; } }

        public Din509ValuesView()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = new Font("Tahoma", 9f, FontStyle.Bold);
            BackColor = SystemColors.Control;
            Size = new Size(240, RowsHeight);
            for (int i = 0; i < Rows; i++)
            {
                labels[i] = new Label { Text = Names[i], AutoSize = false, TextAlign = ContentAlignment.MiddleRight };
                boxes[i] = new TextBox { Tag = Names[i], TextAlign = HorizontalAlignment.Right };
                boxes[i].KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { Commit((TextBox)s); e.SuppressKeyPress = true; } };
                boxes[i].Leave += (s, e) => Commit((TextBox)s);
                Controls.Add(labels[i]);
                Controls.Add(boxes[i]);
            }
            LayoutRows();
        }

        void LayoutRows()
        {
            if (labels[Rows - 1] == null || boxes[Rows - 1] == null) return;   // a resize during construction, before the rows exist
            int x0 = Math.Max(60, Width - RightW);
            for (int i = 0; i < Rows; i++)
            {
                int y = 4 + i * RowH;
                labels[i].SetBounds(x0, y + 2, 66, 20);
                boxes[i].SetBounds(x0 + 68, y, Math.Max(40, Width - x0 - 70), 22);
            }
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutRows(); }

        // Lengths in metres, angles in degrees. fOut = width at the surface (derived for G and H), g = height of the wall flank on the shoulder.
        public void SetState(char form, double r, double t1, double t2, double f, double fOut, double g, double shaftDeg, double wallDeg, bool custom)
        {
            this.form = form; this.r = r; this.t1 = t1; this.t2 = t2; this.f = f; this.fOut = fOut; this.g = g;
            this.shaftDeg = shaftDeg; this.wallDeg = wallDeg; this.custom = custom;
            var v = new[] { r * 1000, t1 * 1000, form == 'E' ? 0 : t2 * 1000, fOut * 1000, g * 1000, shaftDeg, form == 'E' ? 0 : wallDeg };
            var editable = new[] { custom, custom, custom && form != 'E', custom && (form == 'E' || form == 'F'), false, false, false };
            setting = true;
            try
            {
                for (int i = 0; i < Rows; i++)
                {
                    shown[i] = v[i];
                    boxes[i].ReadOnly = !editable[i];
                    boxes[i].TabStop = editable[i];
                    boxes[i].BackColor = editable[i] ? SystemColors.Window : SystemColors.Control;
                    boxes[i].ForeColor = editable[i] ? SystemColors.WindowText : SystemColors.GrayText;
                    boxes[i].Text = v[i].ToString("0.###", CultureInfo.InvariantCulture);
                }
            }
            finally { setting = false; }
            Invalidate();
        }

        // An edit that has not been committed yet (the box still has the focus) is taken over, e.g. when OK is pressed
        public void CommitPending() { var b = ActiveControl as TextBox; if (b != null) Commit(b); }

        void Commit(TextBox b)
        {
            if (setting || b.ReadOnly) return;
            int i = Array.IndexOf(boxes, b);
            double v;
            if (double.TryParse(b.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0)
            {
                if (Math.Abs(v - shown[i]) > 1e-9 && ValueEdited != null) ValueEdited((string)b.Tag, v);
            }
            else SetState(form, r, t1, t2, f, fOut, g, shaftDeg, wallDeg, custom);   // not a number: back to the current value
        }

        // The drawing alone, as a 24 bit bitmap plus an all black (fully opaque) mask, for a PropertyManager bitmap control
        public void SaveBmp(string path, string mask, int W = 330, int H = 200)
        {
            using (var b = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
            {
                using (var gr = Graphics.FromImage(b))
                {
                    gr.Clear(Color.White);
                    gr.SmoothingMode = SmoothingMode.AntiAlias;
                    try { Draw(gr, new RectangleF(0, 0, W, H)); }
                    catch (Exception) { gr.DrawString("cannot draw", Font, Brushes.Firebrick, 4, 4); }
                }
                b.Save(path, System.Drawing.Imaging.ImageFormat.Bmp);
                b.Save(Path.ChangeExtension(path, ".png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            using (var m = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
            {
                using (var gr = Graphics.FromImage(m)) gr.Clear(Color.Black);
                m.Save(mask, System.Drawing.Imaging.ImageFormat.Bmp);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var gr = e.Graphics;
            gr.Clear(BackColor);
            gr.SmoothingMode = SmoothingMode.AntiAlias;
            var area = new RectangleF(0, 0, Math.Max(40, Width - RightW - 4), RowsHeight);
            try { Draw(gr, area); }
            catch (Exception) { gr.DrawString("cannot draw", Font, Brushes.Firebrick, area.X + 4, area.Y + 4); }
        }

        static double Sq(double x) { return x * x; }

        static double[] common;
        static void Common(out double u, out double g, out double t1)
        {
            if (common == null)
            {
                double mu = 0, mg = 0, mt = 0;
                foreach (char c in "EFGH")
                {
                    var pr = Din509Params.From(Din509Table.For(c, 40)[0]);
                    double fo; Din509Table.Profile(c, 0.01, pr.R, pr.T1, pr.T2, pr.F, false, out fo);
                    mu = Math.Max(mu, fo); mt = Math.Max(mt, pr.T1);
                    mg = Math.Max(mg, -Din509Table.WallDepth(c, pr.R, pr.T1, pr.T2));
                }
                common = new[] { mu, mg, mt };
            }
            u = common[0]; g = common[1]; t1 = common[2];
        }

        // The cut profile in (a, y): a along the shaft from the shoulder wall, y = depth below the surface (down)
        void Draw(Graphics gr, RectangleF area)
        {
            const double R = 0.01;   // only the shape matters here, not the shaft diameter
            double fo;
            List<double[]> segs;
            try { segs = Din509Table.Profile(form, R, r, t1, t2, f, false, out fo); }
            catch (Exception ex)
            {
                gr.DrawString(ex.Message, Font, Brushes.Firebrick, area, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
                return;
            }
            double t2e = form == 'E' ? 0 : t2, sa = r - t2e, yc = t1 - r;

            Func<List<double[]>, List<double[]>> sample = sg =>   // a closed profile as points, arcs sampled
            {
                var o = new List<double[]>();
                foreach (var s in sg)
                {
                    if (double.IsNaN(s[4])) { o.Add(new[] { s[0], R - s[1] }); o.Add(new[] { s[2], R - s[3] }); continue; }
                    double ca = s[4], cy = R - s[5], rad = Math.Sqrt(Sq(s[0] - ca) + Sq(R - s[1] - cy));
                    double a0 = Math.Atan2(R - s[1] - cy, s[0] - ca), a1 = Math.Atan2(R - s[3] - cy, s[2] - ca);
                    double d = ((a1 - a0) % (2 * Math.PI) + 2 * Math.PI) % (2 * Math.PI) - 2 * Math.PI;   // the arcs of the profile run with decreasing angle
                    for (int k = 0; k <= 32; k++) { double tt = a0 + d * k / 32; o.Add(new[] { ca + rad * Math.Cos(tt), cy + rad * Math.Sin(tt) }); }
                }
                return o;
            };
            var pts = sample(segs);   // the closed tool outline
            List<double[]> fill = null;   // material that closes the corner between the wall and the arc above the surface (E, and H when its arc meets the wall there)
            try { fill = Din509Table.Fill(form, R, r, t1, t2, false); } catch (Exception) { }

            double cu, cg, ct;
            Common(out cu, out cg, out ct);   // one scale for all forms: the largest extent of E..H at d=40
            double u = Math.Max(cu, 1e-4);
            double aMat = -0.55 * u, aMin = -1.0 * u, aMax = 1.50 * u;   // the collar ends at aMat; the frame leaves room for the dimensions outside, as in the standard
            double yTop = -Math.Max(cg, 0.35 * u) * 1.2 - 0.12 * u, yBot = ct + 0.40 * u;
            const double mx = 8, my = 8;
            double sc = Math.Min((area.Width - 2 * mx) / (aMax - aMin), (area.Height - 2 * my) / (yBot - yTop));
            double ox = area.X + (area.Width - sc * (aMax - aMin)) / 2, oy = area.Y + (area.Height - sc * (yBot - yTop)) / 2;
            Func<double, double, PointF> P = (a, y) => new PointF((float)(ox + (a - aMin) * sc), (float)(oy + (y - yTop) * sc));

            var mat = new GraphicsPath();   // the material: collar left of the wall, shaft below the surface
            mat.AddPolygon(new[] { P(aMat, yTop), P(0, yTop), P(0, 0), P(aMax, 0), P(aMax, yBot), P(aMat, yBot) });
            var tool = new GraphicsPath();
            tool.AddPolygon(pts.Select(q => P(q[0], q[1])).ToArray());

            var fillPath = new GraphicsPath();
            if (fill != null) fillPath.AddPolygon(sample(fill).Select(q => P(q[0], q[1])).ToArray());
            using (var rg = new Region(mat))
            {
                rg.Exclude(tool);
                if (fill != null) rg.Union(fillPath);
                using (var hb = new HatchBrush(HatchStyle.WideUpwardDiagonal, Color.FromArgb(120, 150, 190), Color.FromArgb(222, 232, 246))) gr.FillRegion(hb, rg);
            }
            using (var pen = new Pen(Color.FromArgb(30, 50, 80), 1.6f))
            {
                gr.SetClip(tool, CombineMode.Exclude);
                if (fill != null) gr.SetClip(fillPath, CombineMode.Exclude);
                gr.DrawPath(pen, mat); gr.ResetClip();                                           // the part's outline outside the groove
                gr.SetClip(mat);
                if (fill != null) gr.SetClip(fillPath, CombineMode.Union);
                gr.DrawPath(pen, tool); gr.ResetClip();                                          // the groove's outline where it cuts the material (and the corner fill)
            }
            mat.Dispose(); tool.Dispose(); fillPath.Dispose();

            using (var dash = new Pen(Color.Gray, 1f) { DashStyle = DashStyle.Dash })
            using (var thin = new Pen(Color.FromArgb(60, 60, 60), 1f))
            using (var dim = new Pen(Color.FromArgb(40, 40, 40), 1f) { CustomStartCap = new AdjustableArrowCap(3, 4), CustomEndCap = new AdjustableArrowCap(3, 4) })
            using (var lead = new Pen(Color.FromArgb(40, 40, 40), 1f) { CustomEndCap = new AdjustableArrowCap(3, 4) })
            using (var it = new Font(Font, Font.Style | FontStyle.Italic))
            {
                gr.DrawLine(dash, P(0, 0), P(fo, 0));   // the shaft surface across the groove

                // f: width at the surface
                double yf = yTop + 0.10 * (yBot - yTop);   // above everything else, so nothing crosses it
                var f0 = P(0, yf); var f1 = P(fo, yf); var fs = P(fo, 0);
                gr.DrawLine(dim, f0, f1);
                gr.DrawLine(thin, fs.X, fs.Y - 2, f1.X, f1.Y - 4);
                Lbl(gr, it, "f", (f0.X + f1.X) / 2, f0.Y - 12, false);

                // t1: depth, at the middle of the floor
                double aT = sa;
                foreach (var s in segs) if (double.IsNaN(s[4]) && Math.Abs(s[1] - s[3]) < 1e-12 && Math.Abs(s[1] - (R - t1)) < 1e-9) aT = (s[0] + s[2]) / 2;
                // t1 outside on the right, as in the standard: extension lines carried out, arrows pointing in from outside
                double at1 = 1.32 * u;
                gr.DrawLine(dash, P(fo, 0), P(at1 + 0.04 * u, 0));
                gr.DrawLine(thin, P(aT, t1), P(at1 + 0.04 * u, t1));
                gr.DrawLine(lead, P(at1, -0.22 * u), P(at1, 0)); gr.DrawLine(lead, P(at1, t1 + 0.22 * u), P(at1, t1));
                var tl = P(at1, t1 + 0.22 * u);
                Lbl(gr, it, "t1", tl.X + 3, tl.Y - 6, false);

                // r: corner radius, leader from the arc centre to the arc
                var c = P(sa, yc); var ar = P(sa - 0.7071 * r, yc + 0.7071 * r);
                gr.DrawLine(thin, c.X - 2, c.Y, c.X + 2, c.Y); gr.DrawLine(thin, c.X, c.Y - 2, c.X, c.Y + 2);
                gr.DrawLine(lead, c, ar);
                var rs = gr.MeasureString("r", it); Lbl(gr, it, "r", (c.X + ar.X) / 2 - rs.Width + 2, (c.Y + ar.Y) / 2 - rs.Height + 3, false);   // above the leader line

                // t2: recess into the wall, above the top of the flank, arrows pointing in from outside
                double yt2 = -g - 0.14 * u;
                if (form != 'E')
                {
                    gr.DrawLine(thin, P(-t2e, yc), P(-t2e, yt2 - 0.04 * u));
                    gr.DrawLine(thin, P(0, -g), P(0, yt2 - 0.04 * u));
                    var l0 = P(-t2e - 0.16 * u, yt2); var l1 = P(-t2e, yt2); var r0 = P(0.16 * u, yt2); var r1 = P(0, yt2);
                    gr.DrawLine(lead, l0, l1); gr.DrawLine(lead, r0, r1);
                    Lbl(gr, it, "t2", l0.X - 22, l0.Y - 8, false);
                }

                // g: height of the wall flank, outside the collar on the left
                double ag = -0.80 * u;
                var g0 = P(ag, 0); var g1 = P(ag, -g);
                gr.DrawLine(dash, P(aMat - 0.02 * u, 0), P(0, 0)); gr.DrawLine(thin, P(aMat - 0.02 * u, -g), P(0, -g));
                gr.DrawLine(dash, P(ag - 0.02 * u, 0), P(aMat, 0));
                gr.DrawLine(dim, g0, g1);
                Lbl(gr, it, "g", g0.X - 14, (g0.Y + g1.Y) / 2 - 8, false);

                // flank angles
                // shaft flank angle, as in the standard: the dashed shaft surface carried past the flank's end, an arc between it and the flank, the value above
                var ap = P(fo, 0);
                float ra = (float)(0.30 * u * sc);
                gr.DrawLine(dash, ap.X, ap.Y, P(fo + 0.18 * u, 0).X, ap.Y);
                gr.DrawArc(thin, ap.X - ra, ap.Y - ra, 2 * ra, 2 * ra, (float)(180 - shaftDeg), (float)shaftDeg);
                Lbl(gr, Font, shaftDeg.ToString("0.#", CultureInfo.InvariantCulture) + "°", P(fo + 0.18 * u, 0).X + 3, ap.Y - 17, false);
                if (form != 'E')
                {
                    // wall flank angle, same way: the wall plane carried down (dashed) from where the flank leaves it, an arc, the value beside it
                    var ep = P(0, -g);
                    float rw = (float)(0.30 * u * sc);
                    gr.DrawLine(dash, ep.X, ep.Y, ep.X, ep.Y + rw * 1.25f);
                    gr.DrawArc(thin, ep.X - rw, ep.Y - rw, 2 * rw, 2 * rw, 90f, (float)wallDeg);
                    Lbl(gr, Font, wallDeg.ToString("0.#", CultureInfo.InvariantCulture) + "°", ep.X + 5, ep.Y - 4, false);
                }
            }
        }

        static void Lbl(Graphics gr, Font font, string text, float x, float y, bool background)
        {
            var size = gr.MeasureString(text, font);
            if (background) gr.FillRectangle(Brushes.White, x, y, size.Width - 3, size.Height - 2);
            gr.DrawString(text, font, Brushes.Black, x, y);
        }
    }
}
