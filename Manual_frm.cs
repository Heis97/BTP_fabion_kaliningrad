using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.Globalization;
using Active_Directory_Worker.Interfaces;

namespace BTP
{
    public partial class Manual_frm : Form, ILanguageChangable
    {
        int X = 0;
        int Y = 1;

        // Fabion: номера осей = индексы моторов Octopus (0 X, 1 Y, 2 Z1, 3 E1, 4 Z2, 5 E2, 6 Z3, 7 E3)
        int Z1 = ChanelGateway.AXIS_Z1;
        int Z2 = ChanelGateway.AXIS_Z2;
        int Z3 = ChanelGateway.AXIS_Z3;

        int F1 = ChanelGateway.AXIS_E1;   // поршень шприца 1 (E1)
        int F2 = ChanelGateway.AXIS_E2;   // E2
        int F3 = ChanelGateway.AXIS_E3;   // E3

        public Label status_label;
        public Manual_frm()
        {
            CallBackMy2.callbackEventHandler = new CallBackMy2.callbackEvent(this.Reload);
            InitializeComponent();
            status_label = MachinePosX;
            FabionLayout();
        }

        //---------------- Fabion: раскладка окна «Ручной» ----------------
        // Блок XY (кнопки и стрелки) и блоки шприцов увеличиваются в ОДНО и то же число раз,
        // поэтому кнопки шприцов одного размера с кнопками XY. Картинки кнопок растягиваются
        // вместе с кнопками (свои копии списков картинок), так что вид и цвета не меняются.
        // Кнопки «Платформа» и «Охлаждение шприца» убраны (температура — на главном экране),
        // координаты и скорости стоят под увеличенным блоком XY. Под каждым шприцом — кнопка захвата.
        const int XY_CROSS_BOTTOM = 400;      // в дизайнере: всё выше — кнопки XY, ниже — координаты и скорости
        readonly System.Collections.Generic.Dictionary<Control, Rectangle> origBounds = new System.Collections.Generic.Dictionary<Control, Rectangle>();
        readonly System.Collections.Generic.Dictionary<Control, float> origFont = new System.Collections.Generic.Dictionary<Control, float>();
        readonly System.Collections.Generic.Dictionary<Control, ImageList> origImages = new System.Collections.Generic.Dictionary<Control, ImageList>();
        readonly System.Collections.Generic.Dictionary<ImageList, ImageList> scaledImages = new System.Collections.Generic.Dictionary<ImageList, ImageList>();
        float scaledImagesK = 0;
        readonly Button[] gripBtns = new Button[3];
        readonly bool[] gripped = new bool[3];

        // Сколько шприцов показывать на экране «Ручной» (третий убран; поставить 3, чтобы вернуть)
        const int SYRINGES_SHOWN = 2;
        // Типоразмеры шприцов: объём, мл → внутренний диаметр, мм (шприцы BD Plastipak; поменяйте под свои)
        static readonly int[] SYRINGE_ML = { 3, 5, 10 };
        static readonly double[] SYRINGE_DIAM_MM = { 8.66, 12.06, 14.50 };
        readonly Button[,] syrSizeBtns = new Button[3, 3];

        void LayoutSyringes()
        {
            var groups = new[] { S1GB, S2GB, S3GB };
            if (origBounds.Count == 0)   // размеры из дизайнера — запоминаются один раз
            {
                RememberTree(manual_xyz_gp);
                foreach (var g in groups) RememberTree(g);
            }
            RearrangeSyringeGroups();   // каждый раз: после смены языка скрытое могло снова появиться

            // третий шприц
            for (int i = SYRINGES_SHOWN; i < 3; i++) groups[i].Visible = false;
            if (SYRINGES_SHOWN < 3) S3Btn.Visible = false;
            // нули машины — убраны
            SetMachineZero.Visible = false;
            SetWorkZero.Visible = false;

            // убранные кнопки
            button1.Visible = false;       // «Охлаждение шприца»
            HotPlateBtn.Visible = false;   // «Платформа»
            CoolingBtn.Visible = false;    // «Охлаждение»
            UVLightBtn.Visible = false;    // «УФ»
            lab_prog_cur.Visible = false;  // служебная надпись prog_cur
            manual_xyz_gp.Text = "";       // заголовок «Control»

            // нижняя часть блока XY (координаты, скорости) — её высота не меняется
            int lowerTop = int.MaxValue, lowerBottom = 0;
            foreach (Control ch in manual_xyz_gp.Controls)
            {
                if (ch == button1 || ch == HotPlateBtn || !origBounds.TryGetValue(ch, out var r) || r.Top < XY_CROSS_BOTTOM) continue;
                lowerTop = Math.Min(lowerTop, r.Top); lowerBottom = Math.Max(lowerBottom, r.Bottom);
            }
            var xy0 = origBounds[manual_xyz_gp];
            var g0 = origBounds[S1GB];
            const int gap = 14, btnGap = 8, btnH = 60;
            int panelH = xy0.Height, top = xy0.Top;
            int right = ClientSize.Width - 14;

            // общий коэффициент: блок XY + координаты по высоте, шприцы + кнопка захвата по высоте, всё по ширине
            float kXY = (panelH - 10 - (lowerBottom - lowerTop) - (lowerTop - XY_CROSS_BOTTOM)) / (float)XY_CROSS_BOTTOM;
            float kS = (panelH - btnGap - btnH) / (float)g0.Height;
            float kW = (right - xy0.Left - (SYRINGES_SHOWN + 1) * gap) / (float)(xy0.Width + SYRINGES_SHOWN * g0.Width);
            float k = Math.Max(1f, Math.Min(kXY, Math.Min(kS, kW)));

            // блок XY
            int xyW = (int)(xy0.Width * k);
            manual_xyz_gp.Bounds = new Rectangle(xy0.Left, top, xyW, panelH);
            SetFont(manual_xyz_gp, k);
            int dy = (int)(XY_CROSS_BOTTOM * k) - XY_CROSS_BOTTOM;
            foreach (Control ch in manual_xyz_gp.Controls)
            {
                if (!origBounds.TryGetValue(ch, out var r)) continue;
                if (r.Top < XY_CROSS_BOTTOM) { SetFont(ch, k); ch.Bounds = ScaleRect(r, k); SetImages(ch, k); ScaleChildren(ch, k); }
                else { SetFont(ch, 1f); ch.Bounds = new Rectangle(r.X, r.Y + dy, r.Width, r.Height); }   // только сдвиг вниз
            }

            // «Дом» — верхний левый угол блока XY: базирование Z1, Z2, затем X, Y
            if (homeBtn == null)
            {
                homeBtn = new Button { TabStop = false };
                homeBtn.Click += HomeBtn_Click;
                manual_xyz_gp.Controls.Add(homeBtn);
            }
            homeBtn.FlatStyle = S1Btn.FlatStyle;
            homeBtn.FlatAppearance.BorderColor = S1Btn.FlatAppearance.BorderColor;
            homeBtn.FlatAppearance.BorderSize = S1Btn.FlatAppearance.BorderSize;
            homeBtn.ForeColor = S1Btn.ForeColor;
            homeBtn.BackColor = S1Btn.BackColor;
            homeBtn.UseVisualStyleBackColor = S1Btn.UseVisualStyleBackColor;
            homeBtn.Font = new Font(S1Btn.Font.FontFamily, S1Btn.Font.Size, FontStyle.Bold);
            // кнопки калибровки — крупные, до левого плеча креста (-X): две друг под другом над ним
            int armTop = int.MaxValue;
            foreach (Control ch in manual_xyz_gp.Controls)
                if (IsCrossControl(ch) && ch.Left < 60) armTop = Math.Min(armTop, ch.Top);
            if (armTop == int.MaxValue) armTop = (int)(220 * k);
            int hbH = Math.Max(40, (armTop - 10 - 8 - 6) / 2);
            homeBtn.Bounds = new Rectangle(6, 10, (int)(120 * k), hbH);
            homeBtn.BringToFront();

            // «Дом E» — под «Дом»: базирование кареток поршней (отдельно, т.к. шприцы не всегда можно снять)
            if (homeEBtn == null)
            {
                homeEBtn = new Button { TabStop = false };
                homeEBtn.Click += HomeEBtn_Click;
                manual_xyz_gp.Controls.Add(homeEBtn);
            }
            homeEBtn.FlatStyle = homeBtn.FlatStyle;
            homeEBtn.FlatAppearance.BorderColor = homeBtn.FlatAppearance.BorderColor;
            homeEBtn.FlatAppearance.BorderSize = homeBtn.FlatAppearance.BorderSize;
            homeEBtn.ForeColor = homeBtn.ForeColor;
            homeEBtn.BackColor = homeBtn.BackColor;
            homeEBtn.UseVisualStyleBackColor = homeBtn.UseVisualStyleBackColor;
            homeEBtn.Font = new Font(S1Btn.Font.FontFamily, S1Btn.Font.Size, FontStyle.Bold);
            homeEBtn.Bounds = new Rectangle(6, homeBtn.Bottom + 8, homeBtn.Width, homeBtn.Height);
            homeEBtn.BringToFront();
            FitText(homeBtn, "Калибровка XYZ");
            FitText(homeEBtn, "Калибровка E");

            // крест XY — правее, чтобы не заезжал под кнопки калибровки XYZ / E (кнопки S1, S2 остаются на месте)
            int crossShift = 0;
            foreach (Control ch in manual_xyz_gp.Controls)
                if (IsCrossControl(ch) && ch.Bottom > homeBtn.Top && ch.Top < homeEBtn.Bottom)
                    crossShift = Math.Max(crossShift, homeBtn.Right + 10 - ch.Left);
            if (crossShift > 0)
                foreach (Control ch in manual_xyz_gp.Controls)
                    if (IsCrossControl(ch)) ch.Left += crossShift;
            ApplyCalibColors();

            LayoutCoordSystemBtns();

            // шприцы
            int w = (int)(g0.Width * k), h = (int)(g0.Height * k);
            int left = manual_xyz_gp.Right + gap;
            int x0 = left + Math.Max(0, (right - left - (SYRINGES_SHOWN * w + (SYRINGES_SHOWN - 1) * gap)) / 2);
            for (int i = 0; i < SYRINGES_SHOWN; i++)
            {
                var g = groups[i];
                SetFont(g, k);
                ScaleChildren(g, k);
                g.Bounds = new Rectangle(x0 + i * (w + gap), top, w, h);

                if (gripBtns[i] == null)
                {
                    int idx = i;
                    gripBtns[i] = new Button { TabStop = false };
                    gripBtns[i].Click += (s, e) => GripClick(idx);
                    Controls.Add(gripBtns[i]);
                }
                var b = gripBtns[i];
                // тот же вид, что у кнопок шприца («Поиск нуля»)
                b.FlatStyle = S1HomeBtn.FlatStyle;
                b.FlatAppearance.BorderColor = S1HomeBtn.FlatAppearance.BorderColor;
                b.FlatAppearance.BorderSize = S1HomeBtn.FlatAppearance.BorderSize;
                b.ForeColor = S1HomeBtn.ForeColor;
                b.Font = S1HomeBtn.Font;
                b.Bounds = new Rectangle(g.Left, g.Bottom + btnGap, w, btnH);
                UpdateGripBtn(i);
            }
            UpdateSyringeSizeBtns();

            // «Калибровка» в блоках шприцов — по лазерам
            foreach (var cb in new[] { S1CalibrateBtn, S2CalibrateBtn, S3CalibrateBtn })
                FitText(cb, "Лазерная калибровка");
        }

        // Кнопки креста XY (верхняя часть блока, кроме кнопок калибровки, S1..S3 и скрытых).
        // Visible здесь не подходит: до показа формы он false у всех.
        bool IsCrossControl(Control ch)
        {
            if (ch == homeBtn || ch == homeEBtn || ch == S1Btn || ch == S2Btn || ch == S3Btn) return false;
            if (ch == button1 || ch == HotPlateBtn || ch == CoolingBtn || ch == UVLightBtn || ch == lab_prog_cur || ch == SetMachineZero || ch == SetWorkZero) return false;
            return origBounds.TryGetValue(ch, out var r) && r.Top < XY_CROSS_BOTTOM;
        }

        // Подсветка выполненных калибровок зелёным: XYZ и E — по концевикам после нажатия кнопки
        // (держится до следующего нажатия или перезапуска программы), лазерная — по данным шлюза.
        enum CalibState { None, Running, Done }
        CalibState calXYZ = CalibState.None, calE = CalibState.None;
        bool calXYZSeenStage;
        DateTime calXYZStart, calEStart;
        readonly bool[] calLaser = new bool[3];
        void UpdateCalibState(Connection.GatewayState st)
        {
            bool changed = false;
            var now = DateTime.Now;
            if (calXYZ == CalibState.Running)
            {
                // плата: стадия базирования 1 (Z) -> 2 (XY) -> 0; в конце все оси стоят на концевиках
                if (st.HomingStage != 0) calXYZSeenStage = true;
                else if (calXYZSeenStage || (now - calXYZStart).TotalSeconds > 5)
                {
                    bool ok = calXYZSeenStage && st.Endstops[0] && st.Endstops[1];
                    for (int i = 0; i < SYRINGES_SHOWN; i++) ok &= st.Endstops[2 + 2 * i];   // Z1, Z2(, Z3)
                    calXYZ = ok ? CalibState.Done : CalibState.None;
                    changed = true;
                }
            }
            if (calE == CalibState.Running && (now - calEStart).TotalSeconds > 1.5 && !st.MotorsMoving)
            {
                bool ok = true;
                for (int i = 0; i < SYRINGES_SHOWN; i++) ok &= st.Endstops[3 + 2 * i];        // E1, E2(, E3)
                calE = ok ? CalibState.Done : CalibState.None;
                changed = true;
            }
            for (int i = 0; i < 3; i++)
                if (calLaser[i] != st.NozzleCalibrated[i]) { calLaser[i] = st.NozzleCalibrated[i]; changed = true; }
            if (changed) ApplyCalibColors();
        }
        void ApplyCalibColors()
        {
            if (homeBtn == null) return;
            SetDoneColor(homeBtn, calXYZ == CalibState.Done, S1Btn);
            SetDoneColor(homeEBtn, calE == CalibState.Done, S1Btn);
            var calib = new[] { S1CalibrateBtn, S2CalibrateBtn, S3CalibrateBtn };
            for (int i = 0; i < 3; i++) SetDoneColor(calib[i], calLaser[i], S1GetZeroBtn);
        }
        static void SetDoneColor(Button b, bool done, Button like)
        {
            b.UseVisualStyleBackColor = !done && like.UseVisualStyleBackColor;
            b.BackColor = done ? Color.LimeGreen : like.BackColor;
        }

        // Текст кнопки; шрифт уменьшается, пока текст не влезет (в одну или две строки)
        static void FitText(Button b, string text)
        {
            b.Text = text;
            var f = b.Font;
            var area = new Size(b.Width - 8, b.Height - 6);
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter;
            float size = f.Size;
            while (size > 6)
            {
                using (var test = new Font(f.FontFamily, size, f.Style, f.Unit, f.GdiCharSet))
                {
                    var need = TextRenderer.MeasureText(text, test, new Size(area.Width, int.MaxValue), flags);
                    if (need.Width <= area.Width && need.Height <= area.Height) break;
                }
                size -= 0.5f;
            }
            if (size != f.Size) b.Font = new Font(f.FontFamily, size, f.Style, f.Unit, f.GdiCharSet);
        }

        // Система координат печати: «Ручная» (нули, выставленные «0 XYZ») или «Авто» (по лазерной калибровке).
        // Две кнопки справа от координат, нажата всегда ровно одна (шлюз: M641 0 / 1).
        RadioButton coordManualBtn, coordAutoBtn;
        Label coordLbl;
        void LayoutCoordSystemBtns()
        {
            if (coordManualBtn == null)
            {
                coordLbl = new Label { Text = "Система координат", AutoSize = true };
                coordManualBtn = new RadioButton { Text = "Ручная", Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter, TabStop = false, AutoCheck = false };
                coordAutoBtn = new RadioButton { Text = "Авто", Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter, TabStop = false, AutoCheck = false };
                coordManualBtn.Click += (s, e) => SetCoordSystem(false);
                coordAutoBtn.Click += (s, e) => SetCoordSystem(true);
                manual_xyz_gp.Controls.Add(coordLbl);
                manual_xyz_gp.Controls.Add(coordManualBtn);
                manual_xyz_gp.Controls.Add(coordAutoBtn);
            }
            coordLbl.Font = label10.Font;
            int x = Math.Max(label10.Right, Math.Max(XToolPos.Right, ZToolPos.Right)) + 40;
            coordLbl.Location = new Point(x, label10.Top);
            int top = XToolPos.Top, bottom = ZToolPos.Bottom;
            int bh = Math.Max(26, (bottom - top - 6) / 2), bw = 130;
            foreach (var b in new[] { coordManualBtn, coordAutoBtn })
            {
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = S1Btn.FlatAppearance.BorderColor;
                b.FlatAppearance.BorderSize = Math.Max(1, S1Btn.FlatAppearance.BorderSize);
                b.FlatAppearance.CheckedBackColor = Color.YellowGreen;
                b.ForeColor = S1Btn.ForeColor;
                b.BackColor = S1Btn.BackColor;
                b.Font = new Font(label10.Font.FontFamily, label10.Font.Size, FontStyle.Regular);
            }
            coordManualBtn.Bounds = new Rectangle(x, top, bw, bh);
            coordAutoBtn.Bounds = new Rectangle(x, top + bh + 6, bw, bh);
            coordLbl.BringToFront(); coordManualBtn.BringToFront(); coordAutoBtn.BringToFront();
            UpdateCoordSystemBtns();
        }
        void SetCoordSystem(bool auto)
        {
            var c = ConnectionData.Value;
            if (c == null || !c.client.Connected) { MessageBox.Show("Нет связи со шлюзом"); UpdateCoordSystemBtns(); return; }
            c.SetAutoCoordSystem(auto);
            UpdateCoordSystemBtns();
        }
        void UpdateCoordSystemBtns()
        {
            if (coordManualBtn == null) return;
            bool auto = ConnectionData.Value != null && ConnectionData.Value.AutoCoordSystem;
            coordManualBtn.Checked = !auto;
            coordAutoBtn.Checked = auto;
        }

        // Внутри блока шприца: убраны «Поиск нуля» и «0 XY», «Калибровка» и «0 XYZ» подняты,
        // вместо полей «Д … мм … %» — три кнопки типоразмера шприца (3 / 5 / 10 мл).
        // Меняются только «размеры из дизайнера», дальше всё масштабируется как обычно.
        void RearrangeSyringeGroups()
        {
            var home = new[] { S1HomeBtn, S2HomeBtn, S3HomeBtn };
            var calib = new[] { S1CalibrateBtn, S2CalibrateBtn, S3CalibrateBtn };
            var zeroXYZ = new[] { S1GetZeroBtn, S2GetZeroBtn, S3GetZeroBtn };
            var zeroXY = new[] { SetZeroXYS1, SetZeroXYS2, SetZeroXYS3 };
            var hide = new Control[][]
            {
                new Control[] { S1DiamTB, S1DiamPrTB, label27, label26, label45 },
                new Control[] { S2DiamTB, S2DiamPrTB, label46, label29, label28 },
                new Control[] { S3DiamTB, S3DiamPrTB },
            };
            var groups = new[] { S1GB, S2GB, S3GB };
            for (int i = 0; i < 3; i++)
            {
                var h = origBounds[home[i]];               // ряд «Поиск нуля»: x 6, ширина 171
                home[i].Visible = false;
                zeroXY[i].Visible = false;
                foreach (var c in hide[i]) c.Visible = false;
                origBounds[calib[i]] = h;                                              // «Калибровка» на место «Поиск нуля»
                origBounds[zeroXYZ[i]] = new Rectangle(h.X, h.Bottom + 2, h.Width, h.Height);                    // «0 XYZ» — под ней, во всю ширину
                int rowY = origBounds[zeroXYZ[i]].Bottom + 4, bw = (h.Width - 2 * 4) / 3;
                for (int j = 0; j < 3; j++)
                {
                    if (syrSizeBtns[i, j] == null)
                    {
                        int ii = i, jj = j;
                        var b = new Button { Text = SYRINGE_ML[j] + " мл", TabStop = false };
                        b.FlatStyle = S1HomeBtn.FlatStyle;
                        b.FlatAppearance.BorderColor = S1HomeBtn.FlatAppearance.BorderColor;
                        b.FlatAppearance.BorderSize = S1HomeBtn.FlatAppearance.BorderSize;
                        b.ForeColor = S1HomeBtn.ForeColor;
                        b.Font = zeroXYZ[i].Font;
                        b.Click += (s, e) => SetSyringeSize(ii, jj);
                        groups[i].Controls.Add(b);
                        syrSizeBtns[i, j] = b;
                    }
                    origBounds[syrSizeBtns[i, j]] = new Rectangle(h.X + j * (bw + 4), rowY, bw, h.Height);
                    origFont[syrSizeBtns[i, j]] = origFont[zeroXYZ[i]] * 0.65f;   // мельче, чтобы «10 мл» влезало в одну строку
                }
            }
        }

        TextBox DiamTB(int i) { return i == 0 ? S1DiamTB : i == 1 ? S2DiamTB : S3DiamTB; }
        TextBox DiamPrTB(int i) { return i == 0 ? S1DiamPrTB : i == 1 ? S2DiamPrTB : S3DiamPrTB; }
        double GetDiam(int i) { return i == 0 ? ConnectionData.S1Diameter : i == 1 ? ConnectionData.S2Diameter : ConnectionData.S3Diameter; }

        // Выбор типоразмера: диаметр поршня этого шприца (по нему считаются кнопки «Поршень», мкл → мм)
        void SetSyringeSize(int i, int j)
        {
            double d = SYRINGE_DIAM_MM[j];
            if (i == 0) { ConnectionData.S1Diameter = d; ConnectionData.S1ProcDiameter = 100; }
            else if (i == 1) { ConnectionData.S2Diameter = d; ConnectionData.S2ProcDiameter = 100; }
            else { ConnectionData.S3Diameter = d; ConnectionData.S3ProcDiameter = 100; }
            DiamTB(i).Text = string.Format("{0:F2}", d);
            DiamPrTB(i).Text = "100";
            UpdateSyringeSizeBtns();
        }
        void UpdateSyringeSizeBtns()
        {
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    var b = syrSizeBtns[i, j];
                    if (b == null) continue;
                    bool sel = Math.Abs(GetDiam(i) - SYRINGE_DIAM_MM[j]) < 0.01;
                    b.UseVisualStyleBackColor = !sel && S1HomeBtn.UseVisualStyleBackColor;
                    b.BackColor = sel ? Color.YellowGreen : S1HomeBtn.BackColor;
                }
        }
        static Rectangle ScaleRect(Rectangle r, float k)
        {
            return new Rectangle((int)Math.Round(r.X * k), (int)Math.Round(r.Y * k), (int)Math.Round(r.Width * k), (int)Math.Round(r.Height * k));
        }
        void SetFont(Control c, float k)
        {
            var f = c.Font;
            c.Font = new Font(f.FontFamily, origFont[c] * k, f.Style, f.Unit, f.GdiCharSet);
        }
        void RememberTree(Control c)
        {
            origBounds[c] = c.Bounds;
            origFont[c] = c.Font.Size;
            var bb = c as ButtonBase;
            if (bb != null && bb.ImageList != null) origImages[c] = bb.ImageList;
            foreach (Control ch in c.Controls) RememberTree(ch);
        }
        void ScaleChildren(Control c, float k)
        {
            foreach (Control ch in c.Controls)
            {
                if (!origBounds.TryGetValue(ch, out var r)) continue;   // добавленные в коде — расставляются отдельно
                SetFont(ch, k);
                ch.Bounds = ScaleRect(r, k);
                SetImages(ch, k);
                ScaleChildren(ch, k);
            }
        }
        // картинки кнопок (стрелки, «+10» и т. п.) — копия списка с увеличенным размером
        void SetImages(Control c, float k)
        {
            if (!origImages.TryGetValue(c, out var src)) return;
            if (scaledImagesK != k) { scaledImages.Clear(); scaledImagesK = k; }
            if (!scaledImages.TryGetValue(src, out var dst))
            {
                var sz = new Size(Math.Min(256, (int)Math.Round(src.ImageSize.Width * k)), Math.Min(256, (int)Math.Round(src.ImageSize.Height * k)));
                dst = new ImageList { ColorDepth = src.ColorDepth, ImageSize = sz, TransparentColor = src.TransparentColor };
                for (int j = 0; j < src.Images.Count; j++) dst.Images.Add(src.Images.Keys[j], src.Images[j]);
                scaledImages[src] = dst;
            }
            var bb = (ButtonBase)c;
            int index = bb.ImageIndex; string key = bb.ImageKey;
            bb.ImageList = dst;
            if (!string.IsNullOrEmpty(key)) bb.ImageKey = key; else bb.ImageIndex = index;
        }

        Button homeBtn;
        Button homeEBtn;
        static bool homeWarned;   // предупреждение про шприцы у «Дом E» — один раз за запуск программы
        void HomeBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.Value == null || !ConnectionData.Value.client.Connected) { MessageBox.Show("Нет связи со шлюзом"); return; }
            ConnectionData.Value.HomeXYZ12();
            calXYZ = CalibState.Running; calXYZSeenStage = false; calXYZStart = DateTime.Now;
            ApplyCalibColors();
        }

        // «Дом E»: каретки поршней E1, E2 едут до нижних концевиков — шприцы при этом должны быть сняты
        void HomeEBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.Value == null || !ConnectionData.Value.client.Connected) { MessageBox.Show("Нет связи со шлюзом"); return; }
            // только при первом базировании поршней за запуск программы
            if (!homeWarned)
            {
                if (MessageBox.Show("Убедитесь, что в экструдерах нет шприцов", "Калибровка E",
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                homeWarned = true;
            }
            ConnectionData.Value.HomePistons();
            calE = CalibState.Running; calEStart = DateTime.Now;
            ApplyCalibColors();
        }

        void GripClick(int i)
        {
            if (ConnectionData.Value == null || !ConnectionData.Value.client.Connected) { MessageBox.Show("Нет связи со шлюзом"); return; }
            gripped[i] = !gripped[i];
            // захват: каретка поршня едет до штока, по концевику штока серво зажимает шприц;
            // отпустить: серво открывается. Положения серво — в settings_printer.json шлюза.
            if (gripped[i]) ConnectionData.Value.GripSyringe(i);
            else ConnectionData.Value.SyringeServo(i, false);
            UpdateGripBtn(i);
        }
        void UpdateGripBtn(int i)
        {
            var b = gripBtns[i];
            b.Text = gripped[i] ? "Отпустить шприц" : "Захватить шприц";
            b.UseVisualStyleBackColor = gripped[i] ? false : S1HomeBtn.UseVisualStyleBackColor;
            b.BackColor = gripped[i] ? Color.LimeGreen : S1HomeBtn.BackColor;
        }

        // Fabion: раскладка меток координат. Вызывается в конструкторе и после смены языка
        // (ChangeFormLanguage заново применяет ресурсы и вернул бы старое положение).
        void FabionLayout()
        {
            LayoutSyringes();   // сначала размеры и положения блоков, потом поправки ниже

            // Fabion: метка X была растянута под строку статуса Klipper и уехала под lab_prog_cur —
            // возвращаем её в столбец «Machine Pos» над Y, тем же размером и шрифтом
            MachinePosX.AutoSize = false;
            MachinePosX.Size = MachinePosY.Size;
            MachinePosX.Font = MachinePosY.Font;
            MachinePosX.TextAlign = MachinePosY.TextAlign;
            MachinePosX.Location = new Point(MachinePosY.Left, MachinePosY.Top - (MachinePosZ.Top - MachinePosY.Top));
            MachinePosX.BringToFront();

            // Fabion: подписи столбцов — как в bioprint_ui: «Машина» (абсолютное) и «Текущая» (с офсетом)
            label9.Text = "Машина";
            label10.Text = "Текущая";

            AddPistonEndstopMarks();
        }

        //---------------- Fabion: индикаторы концевиков поршней (E1..E3) ----------------
        // Над кнопкой «поршень +» — концевик шприца SYR_END n (верхний),
        // под кнопкой «поршень −» — концевик оси E n (нижний). Красный = сработал.
        // Уровень пина SYR_END, при котором концевик считается сработавшим
        // (подтяжка к питанию: концевик на замыкание к GND даёт 0). Если горит наоборот — поставьте 1.
        const int SYR_END_TRIGGERED_LEVEL = 1;   // как syr_end_trig_level в settings_printer.json шлюза
        readonly PictureBox[] pistUpper = new PictureBox[3];
        readonly PictureBox[] pistLower = new PictureBox[3];
        void AddPistonEndstopMarks()
        {
            var groups = new[] { S1GB, S2GB, S3GB };   // скрытые блоки тоже получают индикаторы — им это не мешает
            var pistBtn = new[] { JogS1PistPos, JogS2PistPos, JogS3PistPos };
            var zUpper = new[] { ZS1RL, ZS2RL, ZS3RL };
            var zLower = new[] { ZS1LL, ZS2LL, ZS3LL };
            for (int i = 0; i < 3; i++)
            {
                if (pistUpper[i] == null)   // создаются один раз; при смене языка только переставляются
                {
                    pistUpper[i] = new PictureBox { BackColor = SystemColors.ControlLight, TabStop = false };
                    pistLower[i] = new PictureBox { BackColor = SystemColors.ControlLight, TabStop = false };
                    groups[i].Controls.Add(pistUpper[i]);
                    groups[i].Controls.Add(pistLower[i]);
                }
                pistUpper[i].Bounds = new Rectangle(pistBtn[i].Left, zUpper[i].Top, pistBtn[i].Width, zUpper[i].Height);
                pistLower[i].Bounds = new Rectangle(pistBtn[i].Left, zLower[i].Top, pistBtn[i].Width, zLower[i].Height);
            }
        }
        void UpdatePistonEndstopMarks()
        {
            if (ConnectionData.Value == null || pistUpper[0] == null) return;
            var st = ConnectionData.Value.State;
            for (int i = 0; i < 3; i++)
            {
                bool syr = st.SyrEnd[i] == SYR_END_TRIGGERED_LEVEL;
                bool e = st.Endstops[ChanelGateway.AXES_E[i]];
                var cu = syr ? Color.Red : SystemColors.ControlLight;
                var cl = e ? Color.Red : SystemColors.ControlLight;
                if (pistUpper[i].BackColor != cu) pistUpper[i].BackColor = cu;
                if (pistLower[i].BackColor != cl) pistLower[i].BackColor = cl;
            }
        }

        // Fabion: обновление координат (вызывается из Main_frm ~100 раз в секунду в потоке интерфейса).
        // Левый столбец «Машина» — абсолютное положение машины (xm ym zm от шлюза, Z активного шприца).
        // Правый столбец «Текущая» — в текущей системе координат, с офсетом (xc yc zc, как крупные цифры в bioprint_ui).
        readonly string[] _lastPos = new string[6];
        public void UpdatePositions()
        {
            if (IsDisposed || !Visible || ConnectionData.Value == null) return;
            var st = ConnectionData.Value.State;
            SetIfChanged(MachinePosX, 0, st.PosMachine[0]);
            SetIfChanged(MachinePosY, 1, st.PosMachine[1]);
            SetIfChanged(MachinePosZ, 2, st.PosMachine[2]);
            SetIfChanged(XToolPos, 3, st.PosCurrent[0]);
            SetIfChanged(YToolPos, 4, st.PosCurrent[1]);
            SetIfChanged(ZToolPos, 5, st.PosCurrent[2]);
            UpdateCalibState(st);
        }
        void SetIfChanged(Label lab, int i, double v)
        {
            var t = v.ToString("F3");   // формат текущей культуры — как раньше (ZToolPos читается Convert.ToDouble)
            if (_lastPos[i] == t) return;   // не перерисовываем без изменений
            _lastPos[i] = t;
            lab.Text = t;
        }
        public void UpdateLabelSafe(string text)
        {
            // Проверяем, нужно ли вызывать Invoke
            if (MachinePosX.InvokeRequired)
            {
                MachinePosX.BeginInvoke(new Action<string>(UpdateLabelInternal), text);
            }
            else
            {
                UpdateLabelInternal(text);
            }
        }

        private void UpdateLabelInternal(string text)
        {
            // Fabion: координаты обновляет UpdatePositions() (~100 Гц), здесь ничего не делаем

        }
        //Thread UpdateDataThread = null;
        double OffsetX = 0;
        double OffsetY = 0;
        double OffsetZ1 = 0;
        double OffsetZ2 = 0;
        double OffsetZ3 = 0;
        double OffsetW = 0;
        double OffsetA = 0;
        double OffsetGl = 0;
        double TimerTime = 0;
        double StopTime = 0;



        void Reload(string param)
        {

            vels_GP.Enabled = true;
            UpdatePistonEndstopMarks();

            #region endstop_color
            if (ConnectionData.XRLimit)
            {
                XRL.BackColor = Color.Red;
            }
            else
            {
                XRL.BackColor = SystemColors.Control;
            }
            if (ConnectionData.XLLimit)
            {
                XLL.BackColor = Color.Red;
            }
            else
            {
                XLL.BackColor = SystemColors.Control;
            }

            if (ConnectionData.YRLimit)
            {
                YRL.BackColor = Color.Red;
            }
            else
            {
                YRL.BackColor = SystemColors.Control;
            }
            if (ConnectionData.YLLimit)
            {
                YLL.BackColor = Color.Red;
            }
            else
            {
                YLL.BackColor = SystemColors.Control;
            }

            if (ConnectionData.ZS1RLimit)
            {
                ZS1RL.BackColor = Color.Red;
            }
            else
            {
                ZS1RL.BackColor = SystemColors.Control;
            }
            if (ConnectionData.ZS1LLimit)
            {
                ZS1LL.BackColor = Color.Red;
            }
            else
            {
                ZS1LL.BackColor = SystemColors.Control;
            }

            if (ConnectionData.ZS2RLimit)
            {
                ZS2RL.BackColor = Color.Red;
            }
            else
            {
                ZS2RL.BackColor = SystemColors.Control;
            }
            if (ConnectionData.ZS2LLimit)
            {
                ZS2LL.BackColor = Color.Red;
            }
            else
            {
                ZS2LL.BackColor = SystemColors.Control;
            }

            if (ConnectionData.ZS3RLimit)
            {
                ZS3RL.BackColor = Color.Red;
            }
            else
            {
                ZS3RL.BackColor = SystemColors.Control;
            }
            if (ConnectionData.ZS3LLimit)
            {
                ZS3LL.BackColor = Color.Red;
            }
            else
            {
                ZS3LL.BackColor = SystemColors.Control;
            }
            #endregion
        }

        public void set_pos_lab(string[] pos)
        {
            var disp = ConnectionData.Value.active_disp;
            MachinePosX.Text = pos[1]; MachinePosY.Text = pos[2]; MachinePosZ.Text = pos[3];
            //XToolPos.Text = pos[6]; YToolPos.Text = pos[7]; ZToolPos.Text = pos[8+disp];

        }

        int StartTool;
        /*
                // Обновление данных на экране 
                void UpdateData()
                {
                    while (true)
                    {
                        try
                        {
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_0, ConnectionData.SetXYVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_1, ConnectionData.SetXYVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_2, ConnectionData.SetZVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_3, ConnectionData.SetZVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_4, ConnectionData.SetZVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_5, ConnectionData.SetZVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_6, ConnectionData.SetZVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_7, ConnectionData.SetPtVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_8, ConnectionData.SetPtVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_9, ConnectionData.SetPtVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_14, ConnectionData.SetPFVel);
                            ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_15, ConnectionData.SetPFVel);

                            MachinePosX.Text = string.Format("{0:F2}", ConnectionData.FeedBackX );
                            MachinePosY.Text = string.Format("{0:F2}", ConnectionData.FeedBackY);
                            S1ZPosition.Text = string.Format("{0:F2}", ConnectionData.FeedBackZS1);
                            S2ZPosition.Text = string.Format("{0:F2}", ConnectionData.FeedBackZS2);
                            S3ZPosition.Text = string.Format("{0:F2}", ConnectionData.FeedBackZS3);
                            SpZPosition.Text = string.Format("{0:F2}", ConnectionData.FeedBackZSp);
                            PFZPosition.Text = string.Format("{0:F2}", ConnectionData.FeedBackZPF);
                            XToolPos.Text = string.Format("{0:F2}", ConnectionData.FeedBackX + ConnectionData.XOffset);
                            YToolPos.Text = string.Format("{0:F2}", ConnectionData.FeedBackY + ConnectionData.YOffset);

                            switch (head)
                            {
                                case 1:
                                    ZToolPos.Text = string.Format("{0:F2}", ConnectionData.FeedBackZS1 + ConnectionData.ZOffset);
                                    break;
                                case 2:
                                    ZToolPos.Text = string.Format("{0:F2}", ConnectionData.FeedBackZS2 + ConnectionData.ZOffset);
                                    break;
                                case 3:
                                    ZToolPos.Text = string.Format("{0:F2}", ConnectionData.FeedBackZS3 + ConnectionData.ZOffset);
                                    break;
                                case 4:
                                    ZToolPos.Text = string.Format("{0:F2}", ConnectionData.FeedBackZSp + ConnectionData.ZOffset);
                                    break;
                                case 5:
                                    ZToolPos.Text = string.Format("{0:F2}", ConnectionData.FeedBackZPF + ConnectionData.ZOffset);
                                    break;
                                default:
                                    break;
                            }

                            if (ConnectionData.XRLimit)
                                {
                                    XRL.BackColor = Color.Red;
                                }
                            else
                                {
                                    XRL.BackColor = SystemColors.Control;
                                }
                            if (ConnectionData.XLLimit)
                                {
                                    XLL.BackColor = Color.Red;
                                }
                            else
                                {
                                    XLL.BackColor = SystemColors.Control;
                                }

                            if (ConnectionData.YRLimit)
                                {
                                    YRL.BackColor = Color.Red;
                                }
                            else
                                {
                                    YRL.BackColor = SystemColors.Control;
                                }
                            if (ConnectionData.YLLimit)
                                {
                                    YLL.BackColor = Color.Red;
                                }
                            else
                                {
                                    YLL.BackColor = SystemColors.Control;
                                }

                            if (ConnectionData.ZS1RLimit)
                                {
                                    ZS1RL.BackColor = Color.Red;
                                }
                            else
                                {
                                    ZS1RL.BackColor = SystemColors.Control;
                                }
                            if (ConnectionData.ZS1LLimit)
                                {
                                    ZS1LL.BackColor = Color.Red;
                                }
                            else
                                {
                                    ZS1LL.BackColor = SystemColors.Control;
                                }

                            if (ConnectionData.ZS2RLimit)
                                {
                                    ZS2RL.BackColor = Color.Red;
                                }
                            else
                                {
                                    ZS2RL.BackColor = SystemColors.Control;
                                }
                            if (ConnectionData.ZS2LLimit)
                                {
                                    ZS2LL.BackColor = Color.Red;
                                }
                            else
                                {
                                    ZS2LL.BackColor = SystemColors.Control;
                                }

                            if (ConnectionData.ZS3RLimit)
                                {
                                    ZS3RL.BackColor = Color.Red;
                                }
                            else
                                {
                                    ZS3RL.BackColor = SystemColors.Control;
                                }
                            if (ConnectionData.ZS3LLimit)
                                {
                                    ZS3LL.BackColor = Color.Red;
                                }
                            else
                                {
                                    ZS3LL.BackColor = SystemColors.Control;
                                }

                            if (ConnectionData.ZSpRLimit)
                                {
                                    ZSpRL.BackColor = Color.Red;
                                }
                            else
                                {
                                    ZSpRL.BackColor = SystemColors.Control;
                                }
                            if (ConnectionData.ZSpLLimit)
                            {
                                    ZSpLL.BackColor = Color.Red;
                                }
                            else
                                {
                                    ZSpLL.BackColor = SystemColors.Control;
                                }

                            if (ConnectionData.ZPFRLimit)
                                {
                                    ZPFRL.BackColor = Color.Red;
                                }
                            else
                                {
                                    ZPFRL.BackColor = SystemColors.Control;
                                }
                            if (ConnectionData.ZPFLLimit)
                                {
                                    ZPFLL.BackColor = Color.Red;
                                }
                            else
                                {
                                    ZPFLL.BackColor = SystemColors.Control;
                                }
                        }
                        catch (Exception Ex)
                        {
                            MessageBox.Show(Ex.Message);
                        }
                        Thread.Sleep(100);
                    }

                }
        */
        int[] axes;                              // Массив осей для совместного перемещения
        int[] axes_zero;
        int[] directions;                       // Массив направлений движения для совместного перемещения
        double[] point;                         // Массив перемещений для совместного движения
        int head;                               // Номер головы по оси Z
        int prev_head;                          // Предыдущая голова

        // Установка скорости по оси X и Y
        private void XYVelocity_Scroll(object sender, EventArgs e)
        {
            ConnectionData.SetXYVel = (double)XYVelocity.Value / 100 * ConnectionData.MaxXYVel;
            XYVelocityTB.Text = string.Format("{0:F2}", ConnectionData.SetXYVel);

            ConnectionData.Value.xy_vel = ConnectionData.SetXYVel * 60;
            ;
        }

        private void Zvelocity_Scroll(object sender, EventArgs e)
        {
            ConnectionData.SetZVel = (double)Zvelocity.Value / 100 * ConnectionData.MaxZVel;
            ZVelocityTB.Text = string.Format("{0:F2}", ConnectionData.SetZVel);
            ConnectionData.Value.z_vel = ConnectionData.SetZVel * 60;
        }

        private void PtVelocity_Scroll(object sender, EventArgs e)
        {
            ConnectionData.SetPtVel = (double)PtVelocity.Value / 100 * ConnectionData.MaxPtVel;
            PtVelocityTB.Text = string.Format("{0:F2}", ConnectionData.SetPtVel);
            ConnectionData.Value.e_vel = ConnectionData.SetPtVel * 60;
        }

        private void PFVelocity_Scroll(object sender, EventArgs e)
        {
            ConnectionData.SetPFVel = (double)PFVelocity.Value / 100 * ConnectionData.MaxPFVel;
            PFVelocityTB.Text = string.Format("{0:F2}", ConnectionData.SetPFVel);
        }

        private void CTVelocity_Scroll(object sender, EventArgs e)
        {
            ConnectionData.SetCTVel = (double)CTVelocity.Value / 100 * ConnectionData.MaxCTVel;

            CTVelocityTB.Text = string.Format("{0:F2}", ConnectionData.SetCTVel);
        }

        private void CBVelocity_Scroll(object sender, EventArgs e)
        {
            ConnectionData.SetCBVel = (double)CBVelocity.Value / 100 * ConnectionData.MaxCBVel;
            CBVelocityTB.Text = string.Format("{0:F2}", ConnectionData.SetCBVel);
        }

        private void Manual_frm_Load(object sender, EventArgs e)
        {

            DoubleBuffered = true;
            axes = new int[3]
                  {
                        ConnectionData.Value.ACSC_AXIS_0,
                        ConnectionData.Value.ACSC_AXIS_1,
                        -1
                  };
        }
        private void moveAxis(int axis, int type_moving, double dist)
        {
            try
            {
                Console.WriteLine(type_moving + " " + axis + " " + dist);
                ConnectionData.Value.ToPoint(type_moving, axis, dist);
            }
            catch (COMException Ex)
            {
                ErorMsg(Ex);
            }

        }

        private void jogAxis(int axis, double veloc)
        {

            try
            {
                ConnectionData.Value.Jog(axis, veloc);
            }
            catch (COMException Ex)
            {
                ErorMsg(Ex);
            }

        }

        private void XPos001_Click(object sender, EventArgs e)
        {
            moveAxis(X, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 0.01);
        }


        private void Xpos01_Click(object sender, EventArgs e)
        {
            moveAxis(X, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 0.1);
        }

        private void PosX1_Click(object sender, EventArgs e)
        {
            moveAxis(X, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 1);
        }

        private void PosX10_Click(object sender, EventArgs e)
        {
            Console.WriteLine("moveAx " + X + " " + (int)ConnectionData.Value.ACSC_AMF_RELATIVE + " ");
            moveAxis(X, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 10);
        }

        private void XMin001_Click(object sender, EventArgs e)
        {
            moveAxis(X, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -0.01);
        }

        private void XMin10_Click(object sender, EventArgs e)
        {
            moveAxis(X, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -10);
        }

        private void XMin01_Click(object sender, EventArgs e)
        {
            moveAxis(X, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -0.1);
        }

        private void XMin1_Click(object sender, EventArgs e)
        {
            moveAxis(X, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -1);
        }

        private void YNeg001_Click(object sender, EventArgs e)
        {
            moveAxis(Y, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -0.01);
        }

        private void YNeg01_Click(object sender, EventArgs e)
        {
            moveAxis(Y, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -0.1);
        }

        private void YNeg1_Click(object sender, EventArgs e)
        {
            moveAxis(Y, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -1);
        }

        private void YNeg10_Click(object sender, EventArgs e)
        {
            moveAxis(Y, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -10);
        }

        private void YPos001_Click(object sender, EventArgs e)
        {
            moveAxis(Y, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 0.01);
        }

        private void YPos01_Click(object sender, EventArgs e)
        {
            moveAxis(Y, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 0.1);
        }

        private void YPos1_Click(object sender, EventArgs e)
        {
            moveAxis(Y, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 1);
        }

        private void YPos10_Click(object sender, EventArgs e)
        {
            moveAxis(Y, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 10);
        }

        private void LBBtn_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.KillM(axes);
            ConnectionData.Value.EndSequenceM(axes);
        }

        private void RBBtn_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.KillM(axes);
            ConnectionData.Value.EndSequenceM(axes);
        }

        private void LButBtn_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.KillM(axes);
            ConnectionData.Value.EndSequenceM(axes);
        }

        private void RButBtn_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.KillM(axes);
            ConnectionData.Value.EndSequenceM(axes);
        }

        private void HotPlateBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                if (HotPlateBtn.BackColor == SystemColors.Control)
                {
                    HotPlateBtn.BackColor = Color.YellowGreen;
                    ConnectionData.plate_sup.sendCommand("");
                }
                else
                {
                    HotPlateBtn.BackColor = SystemColors.Control;
                    ConnectionData.plate_sup.sendCommand("");
                }
            }
        }

        private void CoolingBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                if (CoolingBtn.BackColor == SystemColors.Control)
                {
                    CoolingBtn.BackColor = Color.YellowGreen;
                    ConnectionData.Value.fan_on(0);
                }
                else
                {
                    CoolingBtn.BackColor = SystemColors.Control;
                    ConnectionData.Value.fan_off(0);
                }
            }
        }

        private void UVLightBtn_Click(object sender, EventArgs e)
        {
            ConnectionData.Value.device.sendCommand("M410");
            /*if (ConnectionData.bConnected)
            {
                if (UVLightBtn.BackColor == SystemColors.Control)
                {
                    UVLightBtn.BackColor = Color.YellowGreen;
                    ConnectionData.Value.WriteVariable(ConnectionData.Value.ReadVariable("OutVar", ConnectionData.Value.ACSC_NONE) + 4, "OutVar", ConnectionData.Value.ACSC_NONE);
                    //ConnectionData.Value.SetOutput(3, 10, 1); // Включение выхода OUT(0).2
                }
                else
                {
                    UVLightBtn.BackColor = SystemColors.Control;
                    ConnectionData.Value.WriteVariable(ConnectionData.Value.ReadVariable("OutVar", ConnectionData.Value.ACSC_NONE) - 4, "OutVar", ConnectionData.Value.ACSC_NONE);
                    //ConnectionData.Value.SetOutput(3, 10, 0); // Выключение выхода OUT(0).2
                }
            }*/
        }

        private void JogXPBtn_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(X);
        }

        private void JogXMBtn_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(X);
        }

        private void JogYMBtn_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(Y);
        }

        private void JogYPBtn_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(Y);
        }

        private void JogYPBtn_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(Y, ConnectionData.SetXYVel);
        }

        private void JogXPBtn_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(X, ConnectionData.SetXYVel);
        }

        private void JogYMBtn_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(Y, -ConnectionData.SetXYVel);
        }

        private void JogXMBtn_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(X, -ConnectionData.SetXYVel);
        }

        private void LBBtn_MouseDown(object sender, MouseEventArgs e)
        {
            directions = new int[2]
        {
                        ConnectionData.Value.ACSC_NEGATIVE_DIRECTION,
                        ConnectionData.Value.ACSC_POSITIVE_DIRECTION
        };
            if (ConnectionData.bConnected)
            {
                try
                {
                    ConnectionData.Value.JogM(ConnectionData.Value.ACSC_AMF_VELOCITY, axes, directions, ConnectionData.SetXYVel);
                    ConnectionData.Value.EndSequenceM(axes);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void RBBtn_MouseDown(object sender, MouseEventArgs e)
        {
            directions = new int[2]
                {
                        ConnectionData.Value.ACSC_POSITIVE_DIRECTION,
                        ConnectionData.Value.ACSC_POSITIVE_DIRECTION
                };
            if (ConnectionData.bConnected)
            {
                try
                {
                    ConnectionData.Value.JogM(ConnectionData.Value.ACSC_AMF_VELOCITY, axes, directions, ConnectionData.SetXYVel);
                    ConnectionData.Value.EndSequenceM(axes);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void LButBtn_MouseDown(object sender, MouseEventArgs e)
        {
            directions = new int[2]
                {
                        ConnectionData.Value.ACSC_NEGATIVE_DIRECTION,
                        ConnectionData.Value.ACSC_NEGATIVE_DIRECTION
                };
            if (ConnectionData.bConnected)
            {
                try
                {
                    ConnectionData.Value.JogM(ConnectionData.Value.ACSC_AMF_VELOCITY, axes, directions, ConnectionData.SetXYVel);
                    ConnectionData.Value.EndSequenceM(axes);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void RButBtn_MouseDown(object sender, MouseEventArgs e)
        {
            directions = new int[2]
                {
                        ConnectionData.Value.ACSC_POSITIVE_DIRECTION,
                        ConnectionData.Value.ACSC_NEGATIVE_DIRECTION
                };
            if (ConnectionData.bConnected)
            {
                try
                {
                    ConnectionData.Value.JogM(ConnectionData.Value.ACSC_AMF_VELOCITY, axes, directions, ConnectionData.SetXYVel);
                    ConnectionData.Value.EndSequenceM(axes);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        double minX = 0;
        double minY = 0;

        // Выбор дозатора S1 для отображения координат
        private void S1Btn_Click(object sender, EventArgs e)
        {
            ConnectionData.Value.setActiveDisp(0);   // Fabion: шприц 1
            if (S1Btn.BackColor == SystemColors.Control)
            {
                S1Btn.BackColor = Color.YellowGreen;
                S2Btn.BackColor = SystemColors.Control;
                S3Btn.BackColor = SystemColors.Control;
                S1GB.Enabled = true;
                S2GB.Enabled = false;
                S3GB.Enabled = false;
            }

        }

        private void S2Btn_Click(object sender, EventArgs e)
        {
            ConnectionData.Value.setActiveDisp(1);   // шприц 2
            if (S2Btn.BackColor == SystemColors.Control)
            {
                S2Btn.BackColor = Color.YellowGreen;
                S1Btn.BackColor = SystemColors.Control;
                S3Btn.BackColor = SystemColors.Control;
                S1GB.Enabled = false;
                S2GB.Enabled = true;
                S3GB.Enabled = false;
            }
        }

        private void S3Btn_Click(object sender, EventArgs e)
        {
            ConnectionData.Value.setActiveDisp(2);   // шприц 3
            if (S3Btn.BackColor == SystemColors.Control)
            {
                S3Btn.BackColor = Color.YellowGreen;
                S1Btn.BackColor = SystemColors.Control;
                S2Btn.BackColor = SystemColors.Control;
                S1GB.Enabled = false;
                S2GB.Enabled = false;
                S3GB.Enabled = true;

            }

        }


        private void SetWorkZero_Click(object sender, EventArgs e)
        {
            ConnectionData.Value.RunBuffer(ConnectionData.Value.ACSC_BUFFER_4);


            /* point = new double[3]
                            {
                                0,
                                0,
                                0
                            };
            if (ConnectionData.bConnected)
            {
                try
                {
                     switch (head)
                     {
                         case 1:
                            //          point[0] = ConnectionData.XZoffsets;
                            //          point[1] = ConnectionData.YZoffsets;
                            axes_zero = new int[4]
                                    { 
                                        X,
                                        Y,
                                        Z1,
                                        -1
                                     };
                            break;
                         case 2:
                            //         point[0] = ConnectionData.XUoffsets;
                            //         point[1] = ConnectionData.YUoffsets;
                            axes_zero = new int[4]
                                    {
                                         X,
                                        Y,
                                        Z2,
                                        -1
                                    };
                            break;
                         case 3:
                            //         point[0] = ConnectionData.XVoffsets;
                            //         point[1] = ConnectionData.YVoffsets;
                            axes_zero = new int[4]
                                    {
                                         X,
                                        Y,
                                        Z3,
                                        -1
                                    };
                            break;
                        case 4:
                            axes_zero = new int[4]
                                    {
                                        ConnectionData.Value.ACSC_AXIS_0,
                                        ConnectionData.Value.ACSC_AXIS_1,
                                        -1,
                                        -1
                                    };
                            break;
                        case 5:
                            //         point[0] = ConnectionData.XAoffsets;
                            //         point[1] = ConnectionData.YAoffsets;
                            axes_zero = new int[4]
                                    {
                                        ConnectionData.Value.ACSC_AXIS_0,
                                        ConnectionData.Value.ACSC_AXIS_1,
                                        -1,
                                        -1
                                    };
                            break;
                         default:
                    //         point[0] = 0;
                    //         point[1] = 0;
      
                             break;
                     }
                    
                    point[0] = -ConnectionData.ToolX;
                    point[1] = -ConnectionData.ToolY; 
                    point[2] = -Convert.ToDouble(ZToolPos.Text);

                    ConnectionData.Value.ToPointM(ConnectionData.Value.ACSC_AMF_RELATIVE, axes_zero, point);
                    ConnectionData.Value.EndSequenceM(axes);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }*/


        }

        private void ErorMsg(COMException Ex)
        {
            string Str = Dict.LangStrings.Error + Ex.Source + "\n\r";
            Str = Str + Ex.Message + "\n\r";
            Str = Str + "HRESULT:" + String.Format("0x{0:X}", (Ex.ErrorCode));
            MessageBox.Show(Str, "EnableEvent");
        }

        private void SetMachineZero_Click(object sender, EventArgs e)
        {
            ConnectionData.Value.HomeAll();
            /*point = new double[2] { 0, 0 };
            if (ConnectionData.bConnected)
            {
                try
                    {
                    point[0] = 0;
                    point[1] = 0;
                        ConnectionData.Value.ToPointM(0, axes, point);
                        ConnectionData.Value.EndSequenceM(axes);
                    }
                catch (COMException Ex)
                    {
                        ErorMsg(Ex);
                    }
            }*/
        }

        private void ZS1Pos001_Click(object sender, EventArgs e)
        {
            moveAxis(Z1, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 0.01);
        }

        private void ZS1Pos01_Click(object sender, EventArgs e)
        {
            moveAxis(Z1, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 0.1);
        }

        private void ZS1Pos1_Click(object sender, EventArgs e)
        {
            moveAxis(Z1, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 1);
        }

        private void ZS1Pos10_Click(object sender, EventArgs e)
        {
            moveAxis(Z1, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 10);
        }

        private void ZS1Min001_Click(object sender, EventArgs e)
        {
            moveAxis(Z1, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -0.01);
        }

        private void ZS1Min01_Click(object sender, EventArgs e)
        {
            moveAxis(Z1, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -0.1);
        }

        private void ZS1Min1_Click(object sender, EventArgs e)
        {
            moveAxis(Z1, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -1);
        }

        private void ZS1Min10_Click(object sender, EventArgs e)
        {
            moveAxis(Z1, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -10);
        }

        private void JogZS1Pos_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(Z1);
            Console.WriteLine("up");
        }

        private void JogZS1Min_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(Z1);
        }

        private void JogZS1Min_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(Z1, -ConnectionData.SetZVel);
        }

        private void JogZS1Pos_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(Z1, ConnectionData.SetZVel);
            Console.WriteLine("down");
        }

        private void Manual_frm_Shown(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                XYVelocity.Value = (int)(100 * ConnectionData.SetXYVel / ConnectionData.MaxXYVel);
                Zvelocity.Value = (int)(100 * ConnectionData.SetZVel / ConnectionData.MaxZVel);
                PtVelocity.Value = (int)(100 * ConnectionData.SetPtVel / ConnectionData.MaxPtVel);

                XYVelocityTB.Text = string.Format("{0:F2}", ConnectionData.SetXYVel);
                ZVelocityTB.Text = string.Format("{0:F2}", ConnectionData.SetZVel);
                PtVelocityTB.Text = string.Format("{0:F2}", ConnectionData.SetPtVel);

                S1DiamTB.Text = string.Format("{0:F2}", ConnectionData.S1Diameter);
                S2DiamTB.Text = string.Format("{0:F2}", ConnectionData.S2Diameter);
                S3DiamTB.Text = string.Format("{0:F2}", ConnectionData.S3Diameter);

                S1DiamPrTB.Text = string.Format("{0:F0}", ConnectionData.S1ProcDiameter);
                S2DiamPrTB.Text = string.Format("{0:F0}", ConnectionData.S2ProcDiameter);
                S3DiamPrTB.Text = string.Format("{0:F0}", ConnectionData.S3ProcDiameter);
                UpdateSyringeSizeBtns();
            }
        }

        private void S1DiamTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.S1Diameter = Convert.ToDouble(S1DiamTB.Text);
                ConnectionData.S1ProcDiameter = Convert.ToDouble(S1DiamPrTB.Text);
                ConnectionData.Value.WriteVariable(ConnectionData.S1Diameter * ConnectionData.S1ProcDiameter / 100, "S1Diameter", ConnectionData.Value.ACSC_NONE);
            }
        }

        private void S2DiamTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.S2Diameter = Convert.ToDouble(S2DiamTB.Text);
                ConnectionData.S2ProcDiameter = Convert.ToDouble(S2DiamPrTB.Text);
                ConnectionData.Value.WriteVariable(ConnectionData.S2Diameter * ConnectionData.S2ProcDiameter / 100, "S2Diameter", ConnectionData.Value.ACSC_NONE);
            }
        }

        private void S3DiamTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.S3Diameter = Convert.ToDouble(S3DiamTB.Text);
                ConnectionData.S3ProcDiameter = Convert.ToDouble(S3DiamPrTB.Text);
                ConnectionData.Value.WriteVariable(ConnectionData.S3Diameter * ConnectionData.S3ProcDiameter / 100, "S3Diameter", ConnectionData.Value.ACSC_NONE);
            }
        }

        private void XYVelocityTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.SetXYVel = Convert.ToDouble(XYVelocityTB.Text);
                XYVelocity.Value = (int)(100 * ConnectionData.SetXYVel / ConnectionData.MaxXYVel);
                ConnectionData.Value.xy_vel = ConnectionData.SetXYVel * 60;
            }
        }

        private void ZVelocityTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.SetZVel = Convert.ToDouble(ZVelocityTB.Text);
                Zvelocity.Value = (int)(100 * ConnectionData.SetZVel / ConnectionData.MaxZVel);
                ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_2, ConnectionData.SetZVel);
                ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_3, ConnectionData.SetZVel);
                ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_4, ConnectionData.SetZVel);
                ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_5, ConnectionData.SetZVel);
                ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_6, ConnectionData.SetZVel);
            }
        }

        private void PtVelocityTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.SetPtVel = Convert.ToDouble(PtVelocityTB.Text);
                PtVelocity.Value = (int)(100 * ConnectionData.SetPtVel / ConnectionData.MaxPtVel);
                //ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_7, ConnectionData.SetPtVel);
                ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_8, ConnectionData.SetPtVel);
                ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_9, ConnectionData.SetPtVel);
            }
        }

        private void PFVelocityTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.SetPFVel = Convert.ToDouble(PFVelocityTB.Text);
                PFVelocity.Value = (int)(100 * ConnectionData.SetPFVel / ConnectionData.MaxPFVel);
            }
        }

        private void CTVelocityTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.SetCTVel = Convert.ToDouble(CTVelocityTB.Text);
                CTVelocity.Value = (int)(100 * ConnectionData.SetCTVel / ConnectionData.MaxCTVel);
            }
        }

        private void CBVelocityTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.SetCBVel = Convert.ToDouble(CBVelocityTB.Text);
                CBVelocity.Value = (int)(100 * ConnectionData.SetCBVel / ConnectionData.MaxCBVel);
            }
        }

        #region z_but
        private void JogZS2Pos_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(Z2, ConnectionData.SetZVel);
        }

        private void JogZS2Pos_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(Z2);
        }

        private void JogZS3Pos_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(Z3, ConnectionData.SetZVel);
        }

        private void JogZS3Pos_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(Z3);
        }

        private void JogZSPPos_MouseDown(object sender, MouseEventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    // ConnectionData.Value.Jog(ConnectionData.Value.ACSC_AMF_VELOCITY, ConnectionData.Value.ACSC_AXIS_5, ConnectionData.SetZVel);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void JogZSPPos_MouseUp(object sender, MouseEventArgs e)
        {
            //ConnectionData.Value.Kill(ConnectionData.Value.ACSC_AXIS_5);
        }

        private void JogZPfPos_MouseDown(object sender, MouseEventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    // ConnectionData.Value.Jog(ConnectionData.Value.ACSC_AMF_VELOCITY, ConnectionData.Value.ACSC_AXIS_6, ConnectionData.SetZVel);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void JogZPfPos_MouseUp(object sender, MouseEventArgs e)
        {
            //ConnectionData.Value.Kill(ConnectionData.Value.ACSC_AXIS_6);
        }

        private void JogZS2Min_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(Z2, -ConnectionData.SetZVel);
        }

        private void JogZS2Min_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(Z2);
        }

        private void JogZS3Min_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(Z3, -ConnectionData.SetZVel);
        }

        private void JogZS3Min_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(Z3);
        }

        private void JogZSPMin_MouseDown(object sender, MouseEventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ConnectionData.Value.Jog(ConnectionData.Value.ACSC_AMF_VELOCITY, ConnectionData.Value.ACSC_AXIS_5, -ConnectionData.SetZVel);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void JogZSPMin_MouseUp(object sender, MouseEventArgs e)
        {
            //ConnectionData.Value.Kill(ConnectionData.Value.ACSC_AXIS_5);
        }

        private void JogZPfMin_MouseDown(object sender, MouseEventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ConnectionData.Value.Jog(ConnectionData.Value.ACSC_AMF_VELOCITY, ConnectionData.Value.ACSC_AXIS_6, -ConnectionData.SetZVel);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void JogZPfMin_MouseUp(object sender, MouseEventArgs e)
        {
            // ConnectionData.Value.Kill(ConnectionData.Value.ACSC_AXIS_6);
        }

        private void ZS2Pos10_Click(object sender, EventArgs e)
        {
            moveAxis(Z2, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 10);
        }
        private void ZS2Pos1_Click(object sender, EventArgs e)
        {
            moveAxis(Z2, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 1);
        }
        private void ZS2Pos01_Click(object sender, EventArgs e)
        {
            moveAxis(Z2, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 0.1);
        }
        private void ZS2Pos001_Click(object sender, EventArgs e)
        {
            moveAxis(Z2, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 0.01);
        }

        private void ZS2Min001_Click(object sender, EventArgs e)
        {
            moveAxis(Z2, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -0.01);
        }

        private void ZS2Min01_Click(object sender, EventArgs e)
        {
            moveAxis(Z2, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -0.1);
        }

        private void ZS2Min1_Click(object sender, EventArgs e)
        {
            moveAxis(Z2, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -1);
        }

        private void ZS2Min10_Click(object sender, EventArgs e)
        {
            moveAxis(Z2, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -10);
        }

        private void ZS3Pos10_Click(object sender, EventArgs e)
        {
            moveAxis(Z3, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 10);
        }

        private void ZS3Pos1_Click(object sender, EventArgs e)
        {
            moveAxis(Z3, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 1);
        }

        private void ZS3Pos01_Click(object sender, EventArgs e)
        {
            moveAxis(Z3, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 0.1);
        }

        private void ZS3Pos001_Click(object sender, EventArgs e)
        {
            moveAxis(Z3, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, 0.01);
        }

        private void ZS3Min001_Click(object sender, EventArgs e)
        {
            moveAxis(Z3, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -0.01);
        }

        private void ZS3Min01_Click(object sender, EventArgs e)
        {
            moveAxis(Z3, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -0.1);
        }

        private void ZS3Min1_Click(object sender, EventArgs e)
        {
            moveAxis(Z3, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -1);
        }

        private void ZS3Min10_Click(object sender, EventArgs e)
        {
            moveAxis(Z3, (int)ConnectionData.Value.ACSC_AMF_RELATIVE, -10);
        }

        private void ZSPPos10_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_5, 10);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZSPPos1_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_5, 1);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZSPPos01_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_5, 0.1);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZSPPos001_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    // ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_5, 0.01);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZSPMin001_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_5, -0.01);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZSPMin01_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    // ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_5, -0.1);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZSPMin1_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    // ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_5, -1);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZSPMin10_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    // ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_5, -10);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZPfPos10_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    // ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_6, 10);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZPfPos1_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_6, 1);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZPfPos01_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_6, 0.1);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZPfPos001_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_6, 0.01);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZPfMin001_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_6, -0.01);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZPfMin01_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    // ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_6, -0.1);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZPfMin1_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //  ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_6, -1);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void ZPfMin10_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    // ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_6, -10);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void JogS1PistPos_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(F1, ConnectionData.SetPtVel);
        }

        private void JogS1PistPos_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(F1);
        }

        private void JogS1PistMin_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(F1, -ConnectionData.SetPtVel);
        }

        private void JogS1PistMin_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(F1);
        }

        private void JogS2PistPos_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(F2, ConnectionData.SetPtVel);
        }

        private void JogS2PistPos_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(F2);
        }

        private void JogS2PistMin_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(F2, -ConnectionData.SetPtVel);
        }

        private void JogS2PistMin_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(F2);
        }

        private void JogS3PistPos_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(F3, ConnectionData.SetPtVel);
        }

        private void JogS3PistPos_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(F3);
        }

        private void JogS3PistMin_MouseDown(object sender, MouseEventArgs e)
        {
            jogAxis(F3, -ConnectionData.SetPtVel);
        }

        private void JogS3PistMin_MouseUp(object sender, MouseEventArgs e)
        {
            ConnectionData.Value.Kill(F3);
        }

        private void JogPfPistPos_MouseDown(object sender, MouseEventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    double cnt = 0.005 * ConnectionData.PfMix + 0.5;
                    ConnectionData.Value.WriteVariable(ConnectionData.SetPFVel * (1 - cnt), "XPF1", ConnectionData.Value.ACSC_NONE);
                    ConnectionData.Value.WriteVariable(ConnectionData.SetPFVel * cnt, "XPF2", ConnectionData.Value.ACSC_NONE);
                    //ConnectionData.Value.Jog(ConnectionData.Value.ACSC_AMF_VELOCITY, ConnectionData.Value.ACSC_AXIS_14, ConnectionData.SetPFVel * (1 - cnt));
                    //ConnectionData.Value.Jog(ConnectionData.Value.ACSC_AMF_VELOCITY, ConnectionData.Value.ACSC_AXIS_15, ConnectionData.SetPFVel * cnt);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void JogPfPistPos_MouseUp(object sender, MouseEventArgs e)
        {
            // ConnectionData.Value.Kill(ConnectionData.Value.ACSC_AXIS_14);
            // ConnectionData.Value.Kill(ConnectionData.Value.ACSC_AXIS_15);
            ConnectionData.Value.WriteVariable(0, "XPF1", ConnectionData.Value.ACSC_NONE);
            ConnectionData.Value.WriteVariable(0, "XPF2", ConnectionData.Value.ACSC_NONE);
        }

        private void JogPfPistMin_MouseDown(object sender, MouseEventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    double cnt = 0.005 * ConnectionData.PfMix + 0.5;
                    //ConnectionData.Value.Jog(ConnectionData.Value.ACSC_AMF_VELOCITY, ConnectionData.Value.ACSC_AXIS_14, -ConnectionData.SetPFVel * (1 - cnt));
                    //ConnectionData.Value.Jog(ConnectionData.Value.ACSC_AMF_VELOCITY, ConnectionData.Value.ACSC_AXIS_15, -ConnectionData.SetPFVel * cnt);
                    ConnectionData.Value.WriteVariable(-ConnectionData.SetPFVel * (1 - cnt), "XPF1", ConnectionData.Value.ACSC_NONE);
                    ConnectionData.Value.WriteVariable(-ConnectionData.SetPFVel * cnt, "XPF2", ConnectionData.Value.ACSC_NONE);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void JogPfPistMin_MouseUp(object sender, MouseEventArgs e)
        {
            //ConnectionData.Value.Kill(ConnectionData.Value.ACSC_AXIS_14);
            //ConnectionData.Value.Kill(ConnectionData.Value.ACSC_AXIS_15);
            ConnectionData.Value.WriteVariable(0, "XPF1", ConnectionData.Value.ACSC_NONE);
            ConnectionData.Value.WriteVariable(0, "XPF2", ConnectionData.Value.ACSC_NONE);
        }
        #endregion
        private void moveDisp(int axis, string diam, double volume)
        {

            try
            {
                double Dia = Convert.ToDouble(diam);
                ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, axis, volume / ((Math.PI * Math.Pow(Dia, 2) / 4)));
                ConnectionData.Value.device.sendCommand("M84 E");
            }
            catch (COMException Ex)
            {
                ErorMsg(Ex);
            }

        }
        #region disp_but
        private void S1PistPos100_Click(object sender, EventArgs e)
        {
            moveDisp(F1, S1DiamTB.Text, 100);
        }

        private void S1PistPos10_Click(object sender, EventArgs e)
        {
            moveDisp(F1, S1DiamTB.Text, 10);
        }

        private void S1PistPos1_Click(object sender, EventArgs e)
        {
            moveDisp(F1, S1DiamTB.Text, 1);
        }

        private void S1PistPos01_Click(object sender, EventArgs e)
        {
            moveDisp(F1, S1DiamTB.Text, 0.1);
        }

        private void S1PistMin01_Click(object sender, EventArgs e)
        {
            moveDisp(F1, S1DiamTB.Text, -0.1);
        }

        private void S1PistMin1_Click(object sender, EventArgs e)
        {
            moveDisp(F1, S1DiamTB.Text, -1);
        }

        private void S1PistMin10_Click(object sender, EventArgs e)
        {
            moveDisp(F1, S1DiamTB.Text, -10);
        }

        private void S1PistMin100_Click(object sender, EventArgs e)
        {
            moveDisp(F1, S1DiamTB.Text, -100);
        }

        private void S2PistPos100_Click(object sender, EventArgs e)
        {
            moveDisp(F2, S2DiamTB.Text, 100);
        }

        private void S2PistPos10_Click(object sender, EventArgs e)
        {
            moveDisp(F2, S2DiamTB.Text, 10);
        }

        private void S2PistPos1_Click(object sender, EventArgs e)
        {
            moveDisp(F2, S2DiamTB.Text, 1);
        }

        private void S2PistPos01_Click(object sender, EventArgs e)
        {
            moveDisp(F2, S2DiamTB.Text, 0.1);
        }

        private void S2PistMin01_Click(object sender, EventArgs e)
        {
            moveDisp(F2, S2DiamTB.Text, -0.1);
        }

        private void S2PistMin1_Click(object sender, EventArgs e)
        {
            moveDisp(F2, S2DiamTB.Text, -1);
        }

        private void S2PistMin10_Click(object sender, EventArgs e)
        {
            moveDisp(F2, S2DiamTB.Text, -10);
        }

        private void S2PistMin100_Click(object sender, EventArgs e)
        {
            moveDisp(F2, S2DiamTB.Text, -100);
        }

        private void S3PistPos100_Click(object sender, EventArgs e)
        {
            moveDisp(F3, S3DiamTB.Text, 100);
        }

        private void S3PistPos10_Click(object sender, EventArgs e)
        {
            moveDisp(F3, S3DiamTB.Text, 10);
        }

        private void S3PistPos1_Click(object sender, EventArgs e)
        {
            moveDisp(F3, S3DiamTB.Text, 1);
        }

        private void S3PistPos01_Click(object sender, EventArgs e)
        {
            moveDisp(F3, S3DiamTB.Text, 0.1);
        }

        private void S3PistMin01_Click(object sender, EventArgs e)
        {
            moveDisp(F3, S3DiamTB.Text, -0.1);
        }

        private void S3PistMin1_Click(object sender, EventArgs e)
        {
            moveDisp(F3, S3DiamTB.Text, -1);
        }

        private void S3PistMin10_Click(object sender, EventArgs e)
        {
            moveDisp(F3, S3DiamTB.Text, -10);
        }

        private void S3PistMin100_Click(object sender, EventArgs e)
        {
            moveDisp(F3, S3DiamTB.Text, -100);
        }

        private void PfPistPos100_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    Preeflow_Timer.Enabled = false;
                    double cnt = 0.005 * ConnectionData.PfMix + 0.5;
                    TimerTime = 0;
                    Preeflow_Timer.Enabled = true;
                    StopTime = (4 * 100 / (Math.PI * Math.Pow(ConnectionData.PF1Diameter, 2)) / ConnectionData.SetPFVel / 60 * 100);
                    ConnectionData.Value.WriteVariable(ConnectionData.SetPFVel * (1 - cnt), "XPF1", ConnectionData.Value.ACSC_NONE);
                    ConnectionData.Value.WriteVariable(ConnectionData.SetPFVel * cnt, "XPF2", ConnectionData.Value.ACSC_NONE);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void PfPistPos10_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    Preeflow_Timer.Enabled = false;
                    double cnt = 0.005 * ConnectionData.PfMix + 0.5;
                    TimerTime = 0;
                    Preeflow_Timer.Enabled = true;
                    StopTime = (4 * 10 / (Math.PI * Math.Pow(ConnectionData.PF1Diameter, 2)) / ConnectionData.SetPFVel / 60 * 100);
                    ConnectionData.Value.WriteVariable(ConnectionData.SetPFVel * (1 - cnt), "XPF1", ConnectionData.Value.ACSC_NONE);
                    ConnectionData.Value.WriteVariable(ConnectionData.SetPFVel * cnt, "XPF2", ConnectionData.Value.ACSC_NONE);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void PfPistPos1_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    Preeflow_Timer.Enabled = false;
                    double cnt = 0.005 * ConnectionData.PfMix + 0.5;
                    TimerTime = 0;
                    Preeflow_Timer.Enabled = true;
                    StopTime = (4 * 1 / (Math.PI * Math.Pow(ConnectionData.PF1Diameter, 2)) / ConnectionData.SetPFVel / 60 * 100);
                    ConnectionData.Value.WriteVariable(ConnectionData.SetPFVel * (1 - cnt), "XPF1", ConnectionData.Value.ACSC_NONE);
                    ConnectionData.Value.WriteVariable(ConnectionData.SetPFVel * cnt, "XPF2", ConnectionData.Value.ACSC_NONE);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void PfPistPos01_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    Preeflow_Timer.Enabled = false;
                    double cnt = 0.005 * ConnectionData.PfMix + 0.5;
                    TimerTime = 0;
                    Preeflow_Timer.Enabled = true;
                    StopTime = (4 * 0.1 / (Math.PI * Math.Pow(ConnectionData.PF1Diameter, 2)) / ConnectionData.SetPFVel / 60 * 100);
                    ConnectionData.Value.WriteVariable(ConnectionData.SetPFVel * (1 - cnt), "XPF1", ConnectionData.Value.ACSC_NONE);
                    ConnectionData.Value.WriteVariable(ConnectionData.SetPFVel * cnt, "XPF2", ConnectionData.Value.ACSC_NONE);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void PfPistMin01_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    Preeflow_Timer.Enabled = false;
                    double cnt = 0.005 * ConnectionData.PfMix + 0.5;
                    TimerTime = 0;
                    Preeflow_Timer.Enabled = true;
                    StopTime = (4 * 0.1 / (Math.PI * Math.Pow(ConnectionData.PF1Diameter, 2)) / ConnectionData.SetPFVel / 60 * 100);
                    ConnectionData.Value.WriteVariable(-ConnectionData.SetPFVel * (1 - cnt), "XPF1", ConnectionData.Value.ACSC_NONE);
                    ConnectionData.Value.WriteVariable(-ConnectionData.SetPFVel * cnt, "XPF2", ConnectionData.Value.ACSC_NONE);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void PfPistMin1_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    Preeflow_Timer.Enabled = false;
                    double cnt = 0.005 * ConnectionData.PfMix + 0.5;
                    TimerTime = 0;
                    Preeflow_Timer.Enabled = true;
                    StopTime = (4 * 1 / (Math.PI * Math.Pow(ConnectionData.PF1Diameter, 2)) / ConnectionData.SetPFVel / 60 * 100);
                    ConnectionData.Value.WriteVariable(-ConnectionData.SetPFVel * (1 - cnt), "XPF1", ConnectionData.Value.ACSC_NONE);
                    ConnectionData.Value.WriteVariable(-ConnectionData.SetPFVel * cnt, "XPF2", ConnectionData.Value.ACSC_NONE);

                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void PfPistMin10_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    Preeflow_Timer.Enabled = false;
                    double cnt = 0.005 * ConnectionData.PfMix + 0.5;
                    TimerTime = 0;
                    Preeflow_Timer.Enabled = true;
                    StopTime = (4 * 10 / (Math.PI * Math.Pow(ConnectionData.PF1Diameter, 2)) / ConnectionData.SetPFVel / 60 * 100);
                    ConnectionData.Value.WriteVariable(-ConnectionData.SetPFVel * (1 - cnt), "XPF1", ConnectionData.Value.ACSC_NONE);
                    ConnectionData.Value.WriteVariable(-ConnectionData.SetPFVel * cnt, "XPF2", ConnectionData.Value.ACSC_NONE);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void PfPistMin100_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    Preeflow_Timer.Enabled = false;
                    double cnt = 0.005 * ConnectionData.PfMix + 0.5;
                    TimerTime = 0;
                    Preeflow_Timer.Enabled = true;
                    StopTime = (4 * 100 / (Math.PI * Math.Pow(ConnectionData.PF1Diameter, 2)) / ConnectionData.SetPFVel / 60 * 100);
                    ConnectionData.Value.WriteVariable(-ConnectionData.SetPFVel * (1 - cnt), "XPF1", ConnectionData.Value.ACSC_NONE);
                    ConnectionData.Value.WriteVariable(-ConnectionData.SetPFVel * cnt, "XPF2", ConnectionData.Value.ACSC_NONE);
                    //ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_14, -100 * (1 - cnt));
                    //ConnectionData.Value.ToPoint(ConnectionData.Value.ACSC_AMF_RELATIVE, ConnectionData.Value.ACSC_AXIS_15, -100 * (cnt));
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }
        #endregion
        private void ModifyText(string ProgramFile, string ReplacedText, string ReplaceText)
        {
            string str = string.Empty;
            using (System.IO.StreamReader reader = System.IO.File.OpenText(@ProgramFile))
            {
                str = reader.ReadToEnd();
            }
            str = str.Replace(ReplacedText, ReplaceText);

            using (System.IO.StreamWriter file = new System.IO.StreamWriter(@ProgramFile))
            {
                file.Write(str);
            }
        }

        private void S1HomeBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    if (S1HomeBtn.BackColor == Color.YellowGreen)
                    {
                        S1HomeBtn.BackColor = SystemColors.Control;
                    }
                    else
                    {
                        ConnectionData.Value.HomeDisp(Z1);
                        S1HomeBtn.BackColor = Color.YellowGreen;
                    }
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void S2HomeBtn_Click(object sender, EventArgs e)
        {
            //string Homefile = Application.StartupPath + "\\Data\\Homing.prg";
            if (ConnectionData.bConnected)
            {
                try
                {
                    if (S1HomeBtn.BackColor == Color.YellowGreen)
                    {
                        S1HomeBtn.BackColor = SystemColors.Control;
                    }
                    else
                    {
                        ConnectionData.Value.HomeDisp(Z2);
                        S1HomeBtn.BackColor = Color.YellowGreen;
                    }
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void S3HomeBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    if (S1HomeBtn.BackColor == Color.YellowGreen)
                    {
                        S1HomeBtn.BackColor = SystemColors.Control;
                    }
                    else
                    {
                        ConnectionData.Value.HomeDisp(Z3);
                        S1HomeBtn.BackColor = Color.YellowGreen;
                    }
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void button72_Click(object sender, EventArgs e)
        {
            //string Homefile = Application.StartupPath + "\\Data\\Homing.prg";
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ModifyText(Homefile, "iAxis = ", "iAxis = 5");                                  // Изменяем содержание файла поиска нулевой точки
                    //ConnectionData.Value.LoadBuffersFromFile(Homefile);                             // Загружаем данные в буфер
                    OffsetW = 0;
                    ConnectionData.Value.WriteVariable(5, "iAxis", ConnectionData.Value.ACSC_BUFFER_0);
                    ConnectionData.Value.WriteVariable(ConnectionData.HomeVelocityZ, "Veloc", ConnectionData.Value.ACSC_BUFFER_0);
                    ConnectionData.Value.RunBuffer(ConnectionData.Value.ACSC_BUFFER_0);             // Выполняем буфер
                    //ModifyText(Homefile, "iAxis = 5", "iAxis = ");                                  // Изменяем файл в исходное состояние для следующего использования
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void PFHomeBtn_Click(object sender, EventArgs e)
        {
            //string Homefile = Application.StartupPath + "\\Data\\Homing.prg";
            if (ConnectionData.bConnected)
            {
                try
                {
                    //ModifyText(Homefile, "iAxis = ", "iAxis = 6");                                  // Изменяем содержание файла поиска нулевой точки
                    //ConnectionData.Value.LoadBuffersFromFile(Homefile);                             // Загружаем данные в буфер
                    //OffsetA = 0;
                    ConnectionData.Value.WriteVariable(6, "iAxis", ConnectionData.Value.ACSC_BUFFER_0);
                    ConnectionData.Value.WriteVariable(ConnectionData.HomeVelocityZ, "Veloc", ConnectionData.Value.ACSC_BUFFER_0);
                    ConnectionData.Value.RunBuffer(ConnectionData.Value.ACSC_BUFFER_0);             // Выполняем буфер
                    //ModifyText(Homefile, "iAxis = 6", "iAxis = ");                                  // Изменяем файл в исходное состояние для следующего использования
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void S1GetZeroBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    ConnectionData.Value.zeroDisp(Z1);
                    S1GetZeroBtn.BackColor = Color.YellowGreen;
                    S2GetZeroBtn.BackColor = SystemColors.Control;
                    S3GetZeroBtn.BackColor = SystemColors.Control;
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void S2GetZeroBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    ConnectionData.Value.zeroDisp(Z2);
                    S1GetZeroBtn.BackColor = SystemColors.Control;
                    S2GetZeroBtn.BackColor = Color.YellowGreen;
                    S3GetZeroBtn.BackColor = SystemColors.Control;
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void S3GetZeroBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    ConnectionData.Value.zeroDisp(Z3);
                    S1GetZeroBtn.BackColor = SystemColors.Control;
                    S2GetZeroBtn.BackColor = SystemColors.Control;
                    S3GetZeroBtn.BackColor = Color.YellowGreen;
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        /*       void Calibration(int Axis, double Point)
               {
                   ConnectionData.Value.ExtToPoint(ConnectionData.Value.ACSC_AMF_VELOCITY, Axis, Point, ConnectionData.CalVelocityZ, ConnectionData.CalVelocityZ);
                   ConnectionData.Value.WaitMotionEnd(Axis, 10000);
                   ConnectionData.Value.ExtToPointM(ConnectionData.Value.ACSC_AMF_VELOCITY, axi
               }
               */
        private void S1CalibrateBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                if (S1CalibrateBtn.BackColor == SystemColors.Control)
                {
                    S1CalibrateBtn.BackColor = Color.YellowGreen;
                    ConnectionData.Value.calibrateDisp();
                }
                else
                {
                    S1CalibrateBtn.BackColor = SystemColors.Control;
                    //ConnectionData.Value.SetOutput(0, 4, 0);        // Выключение выхода OUT(0).4
                }
            }
        }

        private void S2CalibrateBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                if (S2CalibrateBtn.BackColor == SystemColors.Control)
                {
                    S2CalibrateBtn.BackColor = Color.YellowGreen;
                    ConnectionData.Value.calibrateDisp();
                }
                else
                {
                    S2CalibrateBtn.BackColor = SystemColors.Control;
                }
            }
        }

        private void S3CalibrateBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                if (S3CalibrateBtn.BackColor == SystemColors.Control)
                {
                    S3CalibrateBtn.BackColor = Color.YellowGreen;
                    ConnectionData.Value.calibrateDisp();
                }
                else
                {
                    S3CalibrateBtn.BackColor = SystemColors.Control;
                }
            }
        }

        private void S1DiamTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            {
                if (e.KeyChar == ',')
                    e.KeyChar = '.';
                if (e.KeyChar != 22)
                    e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
                else
                {
                    double d;
                    e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                    MessageBox.Show(Dict.LangStrings.InsertBuffer);
                }
            }
        }

        private void S2DiamTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            {
                if (e.KeyChar == ',')
                    e.KeyChar = '.';
                if (e.KeyChar != 22)
                    e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
                else
                {
                    double d;
                    e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                    MessageBox.Show(Dict.LangStrings.InsertBuffer);
                }
            }
        }

        private void S3DiamTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            {
                if (e.KeyChar == ',')
                    e.KeyChar = '.';
                if (e.KeyChar != 22)
                    e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
                else
                {
                    double d;
                    e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                    MessageBox.Show(Dict.LangStrings.InsertBuffer);
                }
            }
        }

        private void XYVelocityTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            {
                if (e.KeyChar == ',')
                    e.KeyChar = '.';
                if (e.KeyChar != 22)
                    e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
                else
                {
                    double d;
                    e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                    MessageBox.Show(Dict.LangStrings.InsertBuffer);
                }
            }
        }

        private void ZVelocityTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            {
                if (e.KeyChar == ',')
                    e.KeyChar = '.';
                if (e.KeyChar != 22)
                    e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
                else
                {
                    double d;
                    e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                    MessageBox.Show(Dict.LangStrings.InsertBuffer);
                }
            }
        }

        private void PtVelocityTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            {
                if (e.KeyChar == ',')
                    e.KeyChar = '.';
                if (e.KeyChar != 22)
                    e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
                else
                {
                    double d;
                    e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                    MessageBox.Show(Dict.LangStrings.InsertBuffer);
                }
            }
        }

        private void PFVelocityTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            {
                if (e.KeyChar == ',')
                    e.KeyChar = '.';
                if (e.KeyChar != 22)
                    e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
                else
                {
                    double d;
                    e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                    MessageBox.Show(Dict.LangStrings.InsertBuffer);
                }
            }
        }

        private void CTVelocityTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            {
                if (e.KeyChar == ',')
                    e.KeyChar = '.';
                if (e.KeyChar != 22)
                    e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
                else
                {
                    double d;
                    e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                    MessageBox.Show(Dict.LangStrings.InsertBuffer);
                }
            }
        }

        private void CBVelocityTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            {
                if (e.KeyChar == ',')
                    e.KeyChar = '.';
                if (e.KeyChar != 22)
                    e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
                else
                {
                    double d;
                    e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                    MessageBox.Show(Dict.LangStrings.InsertBuffer);
                }
            }
        }
        private void Manual_frm_FormClosing(object sender, FormClosingEventArgs e)
        {
            try
            {
                // UpdateDataThread.Abort();//прерываем поток
            }
            catch
            {

            }
        }

        public void ChangeFormLanguage(AvaliableLocalizations newLocalization)
        {
            Sett sett1 = new Sett();
            sett1.SetCulture(newLocalization);

            var resources = new ComponentResourceManager(typeof(Manual_frm));
            CultureInfo newCultureInfo = new CultureInfo(EnumDescriptionHelper.GetEnumDescription(newLocalization));

            foreach (Control C in this.Controls)
            {
                resources.ApplyResources(C, C.Name, newCultureInfo);
                if (C is GroupBox)
                {
                    foreach (Control G in C.Controls)
                    {
                        resources.ApplyResources(G, G.Name, newCultureInfo);
                    }
                }
            }
            FabionLayout();
            for (int i = 0; i < _lastPos.Length; i++) _lastPos[i] = null;   // перерисовать координаты
        }

        private void SetZeroXYS1_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //SetZeroXYS1.BackColor = Color.YellowGreen;
                    //OffsetX = OffsetX + ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_0);
                    //OffsetY = OffsetY + ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_1);
                    //ConnectionData.Value.WriteVariable(ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_0) + ConnectionData.GlobalX, "XGLOBAL", ConnectionData.Value.ACSC_NONE);
                    //ConnectionData.Value.WriteVariable(ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_1) + ConnectionData.GlobalY, "YGLOBAL", ConnectionData.Value.ACSC_NONE);
                    //ConnectionData.Value.SetFPosition(ConnectionData.Value.ACSC_AXIS_0, 0);
                    //ConnectionData.Value.SetFPosition(ConnectionData.Value.ACSC_AXIS_1, 0);
                    OffsetX = OffsetX + ConnectionData.ToolX;
                    OffsetY = OffsetY + ConnectionData.ToolY;
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void SetZeroXYS2_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //SetZeroXYS2.BackColor = Color.YellowGreen;
                    //OffsetX = OffsetX + ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_0);
                    //OffsetY = OffsetY + ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_1);
                    //ConnectionData.Value.WriteVariable(ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_0) + ConnectionData.GlobalX, "XGLOBAL", ConnectionData.Value.ACSC_NONE);
                    //ConnectionData.Value.WriteVariable(ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_1) + ConnectionData.GlobalY, "YGLOBAL", ConnectionData.Value.ACSC_NONE);
                    //ConnectionData.Value.SetFPosition(ConnectionData.Value.ACSC_AXIS_0, 0);
                    //ConnectionData.Value.SetFPosition(ConnectionData.Value.ACSC_AXIS_1, 0);
                    OffsetX = OffsetX + ConnectionData.ToolX;
                    OffsetY = OffsetY + ConnectionData.ToolY;
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void SetZeroXYS3_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    //SetZeroXYS3.BackColor = Color.YellowGreen;
                    //OffsetX = OffsetX + ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_0);
                    //OffsetY = OffsetY + ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_1);
                    //ConnectionData.Value.WriteVariable(ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_0) + ConnectionData.GlobalX, "XGLOBAL", ConnectionData.Value.ACSC_NONE);
                    //ConnectionData.Value.WriteVariable(ConnectionData.Value.GetFPosition(ConnectionData.Value.ACSC_AXIS_1) + ConnectionData.GlobalY, "YGLOBAL", ConnectionData.Value.ACSC_NONE);
                    //ConnectionData.Value.SetFPosition(ConnectionData.Value.ACSC_AXIS_0, 0);
                    //ConnectionData.Value.SetFPosition(ConnectionData.Value.ACSC_AXIS_1, 0);
                    OffsetX = OffsetX + ConnectionData.ToolX;
                    OffsetY = OffsetY + ConnectionData.ToolY;
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void Preeflow_Timer_Tick(object sender, EventArgs e)
        {
            if (TimerTime >= StopTime)
            {
                ConnectionData.Value.WriteVariable(0, "XPF1", ConnectionData.Value.ACSC_NONE);
                ConnectionData.Value.WriteVariable(0, "XPF2", ConnectionData.Value.ACSC_NONE);
                Preeflow_Timer.Enabled = false;
            }
            TimerTime = TimerTime + 1;
        }

        private void S1DiamPrTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.S1Diameter = Convert.ToDouble(S1DiamTB.Text);
                ConnectionData.S1ProcDiameter = Convert.ToDouble(S1DiamPrTB.Text);
                ConnectionData.Value.WriteVariable(ConnectionData.S1Diameter * ConnectionData.S1ProcDiameter / 100, "S1Diameter", ConnectionData.Value.ACSC_NONE);
            }
        }

        private void S2DiamPrTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.S2Diameter = Convert.ToDouble(S2DiamTB.Text);
                ConnectionData.S2ProcDiameter = Convert.ToDouble(S2DiamPrTB.Text);
                ConnectionData.Value.WriteVariable(ConnectionData.S2Diameter * ConnectionData.S2ProcDiameter / 100, "S2Diameter", ConnectionData.Value.ACSC_NONE);
            }
        }

        private void S3DiamPrTB_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConnectionData.S3Diameter = Convert.ToDouble(S3DiamTB.Text);
                ConnectionData.S3ProcDiameter = Convert.ToDouble(S3DiamPrTB.Text);
                ConnectionData.Value.WriteVariable(ConnectionData.S3Diameter * ConnectionData.S3ProcDiameter / 100, "S3Diameter", ConnectionData.Value.ACSC_NONE);
            }
        }

        private void S1DiamPrTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == ',')
                e.KeyChar = '.';
            if (e.KeyChar != 22)
                e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
            else
            {
                double d;
                e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                MessageBox.Show(Dict.LangStrings.InsertBuffer);
            }
        }

        private void S2DiamPrTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == ',')
                e.KeyChar = '.';
            if (e.KeyChar != 22)
                e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
            else
            {
                double d;
                e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                MessageBox.Show(Dict.LangStrings.InsertBuffer);
            }
        }

        private void S3DiamPrTB_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == ',')
                e.KeyChar = '.';
            if (e.KeyChar != 22)
                e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back;
            else
            {
                double d;
                e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d < 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
                MessageBox.Show(Dict.LangStrings.InsertBuffer);
            }
        }


    }
}


//
// Библиотека
//
// {
//               if (e.KeyChar == ',')
//                    e.KeyChar = '.';
//                if (e.KeyChar != 22)
//                    e.Handled = !Char.IsDigit(e.KeyChar) && (e.KeyChar != '.' || (((TextBox)sender).Text.Contains(".") && !((TextBox)sender).SelectedText.Contains("."))) && e.KeyChar != (char)Keys.Back && (e.KeyChar != '-' || ((TextBox)sender).SelectionStart != 0 || (((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-")));
//                else
//                {
//                    double d;
//e.Handled = !double.TryParse(Clipboard.GetText(), out d) || (d< 0 && (((TextBox)sender).SelectionStart != 0 || ((TextBox)sender).Text.Contains("-") && !((TextBox)sender).SelectedText.Contains("-"))) || ((d - (int)d) != 0 && ((TextBox)sender).Text.Contains(",") && !((TextBox)sender).SelectedText.Contains(","));
//                   MessageBox.Show("Не удалось вставить содержимое буфера обмена");
//               }
//            }