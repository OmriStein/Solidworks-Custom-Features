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
        public void SaveBmp(string path, string mask, int W = 330, int H = 270)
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

        static readonly double[][] common = new double[2][];
        static void Common(char form, out double u, out double g, out double t1)
        {
            int k = form == 'G' || form == 'H' ? 1 : 0;
            if (common[k] == null)
            {
                double mu = 0, mg = 0, mt = 0;
                foreach (char c in k == 1 ? "GH" : "EF")
                {
                    var pr = Din509Params.From(Din509Table.For(c, 40)[0]);
                    double fo; Din509Table.Profile(c, 0.01, pr.R, pr.T1, pr.T2, pr.F, false, out fo);
                    mu = Math.Max(mu, fo); mt = Math.Max(mt, pr.T1);
                    mg = Math.Max(mg, -Din509Table.WallDepth(c, pr.R, pr.T1, pr.T2));
                }
                common[k] = new[] { mu, mg, mt };
            }
            u = common[k][0]; g = common[k][1]; t1 = common[k][2];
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
            Common(form, out cu, out cg, out ct);   // one scale for E and F, another (larger) one for G and H: the largest extent of the pair at d=40
            double u = Math.Max(cu, 1e-4);
            double gg = form == 'E' ? 0 : g;                       // E has no wall flank
            double aBand = 0.26 * u;                               // width of the hatched strip along the wall, and below the floor
            double aMin = -0.75 * u, aMax = cu + 1.75 * u;
            double yTop = -(Math.Max(cg, 0.35 * u) + (form == 'G' || form == 'H' ? 1.25 : 0.90) * u), yBot = ct + (form == 'F' ? 1.00 : form == 'E' ? 1.00 : 0.45) * u;   // E and F share a frame; F needs room for its 8° arc
            const double mx = 8, my = 8;
            double sc = Math.Min((area.Width - 2 * mx) / (aMax - aMin), (area.Height - 2 * my) / (yBot - yTop));
            double ox = area.X + (area.Width - sc * (aMax - aMin)) / 2, oy = area.Y + (area.Height - sc * (yBot - yTop)) / 2;
            Func<double, double, PointF> P = (a, y) => new PointF((float)(ox + (a - aMin) * sc), (float)(oy + (y - yTop) * sc));

            double al = shaftDeg * Math.PI / 180, th = wallDeg * Math.PI / 180;
            double aH = fo + 0.22 * u, yb = t1 + aBand;           // right end and bottom of the hatched strip
            var tool = new GraphicsPath();
            tool.AddPolygon(pts.Select(q => P(q[0], q[1])).ToArray());
            var fillPath = new GraphicsPath();
            if (fill != null) fillPath.AddPolygon(sample(fill).Select(q => P(q[0], q[1])).ToArray());
            var strip = new GraphicsPath();   // the material that is hatched: a strip along the wall and under the floor, not the whole block
            strip.AddPolygon(new[] { P(-aBand, yTop), P(0, yTop), P(0, 0), P(aH, 0), P(aH, yb), P(-aBand, yb) });
            using (var rg = new Region(strip))
            {
                rg.Exclude(tool);
                if (fill != null) rg.Union(fillPath);
                using (var hb = new HatchBrush(HatchStyle.WideUpwardDiagonal, Color.FromArgb(120, 150, 190), Color.FromArgb(222, 232, 246))) gr.FillRegion(hb, rg);
            }
            using (var pen = new Pen(Color.FromArgb(30, 50, 80), 1.6f))
            using (var edge = new Pen(Color.FromArgb(60, 60, 60), 1f))
            {
                gr.DrawLines(edge, new[] { P(-aBand, yTop), P(-aBand, yb), P(aH, yb), P(aH, 0) });   // thin limit of the hatching
                var part = new GraphicsPath();   // thick: the wall above the groove and the shaft surface beyond it
                part.AddLines(new[] { P(0, yTop), P(0, 0), P(aH, 0) });
                gr.SetClip(tool, CombineMode.Exclude);
                if (fill != null) gr.SetClip(fillPath, CombineMode.Exclude);
                gr.DrawPath(pen, part); gr.ResetClip();
                var big = new GraphicsPath();
                big.AddPolygon(new[] { P(aMin, yTop), P(0, yTop), P(0, 0), P(aMax, 0), P(aMax, yBot), P(aMin, yBot) });
                gr.SetClip(big);
                if (fill != null) gr.SetClip(fillPath, CombineMode.Union);
                gr.DrawPath(pen, tool); gr.ResetClip();                                          // the groove's outline where it cuts the material
                part.Dispose(); big.Dispose();
            }
            tool.Dispose(); fillPath.Dispose(); strip.Dispose();

            using (var dash = new Pen(Color.Gray, 1f) { DashStyle = DashStyle.Dash })
            using (var thin = new Pen(Color.FromArgb(60, 60, 60), 1f))
            using (var dim = new Pen(Color.FromArgb(40, 40, 40), 1f) { CustomStartCap = new AdjustableArrowCap(3, 4), CustomEndCap = new AdjustableArrowCap(3, 4) })
            using (var lead = new Pen(Color.FromArgb(40, 40, 40), 1f) { CustomEndCap = new AdjustableArrowCap(3, 4) })
            using (var it = new Font(Font, Font.Style | FontStyle.Italic))
            {
                double a2 = fo + 0.40 * u, aEnd = fo + 1.45 * u;   // column t1; the surface line runs to the 15° arc
                double aT = sa;
                foreach (var s in segs) if (double.IsNaN(s[4]) && Math.Abs(s[1] - s[3]) < 1e-12 && Math.Abs(s[1] - (R - t1)) < 1e-9) aT = (s[0] + s[2]) / 2;

                // the shaft surface carried to the right (dash-dot) and the shaft flank carried up (thin), with its angle
                gr.DrawLine(thin, P(fo, 0), P(aEnd, 0));
                double Ls = 1.50 * u;
                gr.DrawLine(thin, P(fo, 0), P(fo + Ls * Math.Cos(al), -Ls * Math.Sin(al)));
                var ap = P(fo, 0); float ra = (float)(1.45 * u * sc);
                gr.DrawArc(dim, ap.X - ra, ap.Y - ra, 2 * ra, 2 * ra, (float)-shaftDeg, (float)shaftDeg);
                var sv = shaftDeg.ToString("0.#", CultureInfo.InvariantCulture) + "°";
                RotLbl(gr, Font, sv, ap.X + ra + 1, ap.Y - ra * (float)Math.Sin(al) / 2 + gr.MeasureString(sv, Font).Width / 2, gr);   // centred along the arc

                // t1 (depth) on the right, arrows pointing in from outside
                float ah = (float)(0.12 * u * sc);
                gr.DrawLine(thin, P(aT, t1), P(a2 + 0.06 * u, t1));
                var q0 = P(a2, 0); var q1 = P(a2, t1);
                gr.DrawLine(thin, q0, q1);   // one line through both arrows, carried down past the floor line
                gr.DrawLine(lead, q0.X, q0.Y - ah, q0.X, q0.Y); gr.DrawLine(lead, q1.X, q1.Y + 2 * ah, q1.X, q1.Y);
                RotLbl(gr, it, "t1", q1.X - 14, q1.Y + 2 * ah + 22, gr);

                // r: leader from inside the groove, arrowhead on the arc
                var c = P(sa, yc); var ar = P(sa - 0.7071 * r, yc + 0.7071 * r);
                gr.DrawLine(thin, c.X - 2, c.Y, c.X + 2, c.Y); gr.DrawLine(thin, c.X, c.Y - 2, c.X, c.Y + 2);
                gr.DrawLine(lead, c, ar);
                var rs = gr.MeasureString("r", it); Lbl(gr, it, "r", (c.X + ar.X) / 2 - rs.Width + 2, (c.Y + ar.Y) / 2 - rs.Height + 3, false);

                // f (and t2) above the flank top
                double yf = -(Math.Max(gg, 0.35 * u) + 0.28 * u), yz2 = yf - 0.30 * u;
                gr.DrawLine(thin, P(0, yf - 0.04 * u), P(0, form == 'E' ? yc : -gg));
                gr.DrawLine(thin, P(fo, yf - 0.04 * u), P(fo, 0));
                gr.DrawLine(dim, P(0, yf), P(fo, yf));
                var fm = P(fo / 2, yf); var fsz = gr.MeasureString("f", it); Lbl(gr, it, "f", fm.X - fsz.Width / 2 + 1, fm.Y - 15, false);

                if (form != 'E')
                {
                    // t2: arrow from the left onto the flank's deepest point
                    gr.DrawLine(thin, P(-t2e, yf - 0.04 * u), P(-t2e, yc));
                    var l0 = P(-t2e - 0.28 * u, yf); var l1 = P(-t2e, yf);
                    gr.DrawLine(lead, l0, l1); gr.DrawLine(thin, l1, P(0, yf));   // joined to the wall by a line
                    Lbl(gr, it, "t2", l0.X - 20, l0.Y - 8, true);

                    
                    double xz = (-gg - yz2) * Math.Tan(th);
                    var ep = P(0, -gg);
                    gr.DrawLine(thin, ep, P(xz, yz2));   // the wall flank carried up (reference for the included angle)
                    // g: from the flank top down to the floor, outside on the left
                    double ag = -0.45 * u;
                    gr.DrawLine(thin, ep, P(ag - 0.04 * u, -gg));
                    gr.DrawLine(thin, P(aT, t1), P(ag - 0.04 * u, t1));
                    gr.DrawLine(dim, P(ag, -gg), P(ag, t1));
                    var gm = P(ag, (t1 - gg) / 2); Lbl(gr, it, "g", gm.X - 15, gm.Y - 8, false);

                    if (form == 'F')
                    {
                        // wall flank angle: the wall plane carried down (dash-dot), the flank carried down (thin), the arc between them far below
                        double yb8 = t1 + 0.80 * u;   // below the hatched strip
                        float rw = (float)((yb8 + gg) * sc);
                        gr.DrawLine(thin, P(0, yc), P(0, yb8 + 0.06 * u));
                        gr.DrawLine(thin, ep, new PointF(ep.X - (float)Math.Sin(th) * (rw + 0.06f * (float)(u * sc)), ep.Y + (float)Math.Cos(th) * (rw + 0.06f * (float)(u * sc))));
                        gr.DrawArc(dim, ep.X - rw, ep.Y - rw, 2 * rw, 2 * rw, 90f, (float)wallDeg);
                        var wv = wallDeg.ToString("0.#", CultureInfo.InvariantCulture) + "°"; var wsz = gr.MeasureString(wv, Font);
                        float rq = rw - wsz.Height * 0.8f;
                        Lbl(gr, Font, wv, ep.X - rq * (float)Math.Sin(th / 2) - wsz.Width / 2 + 1, ep.Y + rq * (float)Math.Cos(th / 2) - wsz.Height / 2, true);   // just above the arrows
                    }
                    else
                    {
                        // included angle between the two flanks (G 55°, H 60°): arc about the point where the flanks meet
                        double tt = (fo - gg * 0 + gg * Math.Tan(th)) / (Math.Sin(al) * Math.Tan(th) - Math.Cos(al));
                        double vx = fo + tt * Math.Cos(al), vy = -tt * Math.Sin(al);
                        var V = P(vx, vy);
                        var fe = P((-gg - yz2) * Math.Tan(th), yz2);
                        float rv = 1.25f * (float)Math.Sqrt(Sq(fe.X - V.X) + Sq(fe.Y - V.Y));   // the arc reaches well past both lines' old ends
                        gr.DrawLine(thin, ep, new PointF(V.X + rv * (float)Math.Sin(th), V.Y - rv * (float)Math.Cos(th)));
                        gr.DrawLine(thin, P(fo, 0), new PointF(V.X + rv * (float)Math.Cos(al), V.Y - rv * (float)Math.Sin(al)));
                        float inc = (float)(90 - wallDeg - shaftDeg);
                        gr.DrawArc(dim, V.X - rv, V.Y - rv, 2 * rv, 2 * rv, -(90f - (float)wallDeg), inc);
                        double mid = -(90 - wallDeg - inc / 2) * Math.PI / 180 + 0.0;
                        double ma = (-(90 - wallDeg) + inc / 2) * Math.PI / 180;   // middle of the arc
                        var iv = inc.ToString("0.#", CultureInfo.InvariantCulture) + "°"; var isz = gr.MeasureString(iv, Font);
                        float rl = rv;
                        Lbl(gr, Font, iv, V.X + rl * (float)Math.Cos(ma) - isz.Width / 2 + 1, V.Y + rl * (float)Math.Sin(ma) - isz.Height / 2, true);   // centred on the arc
                    }
                }
            }
        }

        static void RotLbl(Graphics gr, Font font, string text, float x, float y, Graphics _)
        {
            var st = gr.Save();
            gr.TranslateTransform(x, y); gr.RotateTransform(-90);
            gr.DrawString(text, font, Brushes.Black, 0, 0);
            gr.Restore(st);
        }

        static void Lbl(Graphics gr, Font font, string text, float x, float y, bool background)
        {
            var size = gr.MeasureString(text, font);
            if (background) gr.FillRectangle(Brushes.White, x, y, size.Width - 3, size.Height - 2);
            gr.DrawString(text, font, Brushes.Black, x, y);
        }
    }
}
