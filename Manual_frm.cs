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
            AddServoSliders();
        }

        //---------------- Fabion: слайдеры сервоприводов захвата шприцов (0–180°) ----------------
        const int SERVO_COUNT = 3;
        readonly TrackBar[] servoBars = new TrackBar[SERVO_COUNT];
        readonly Label[] servoLabels = new Label[SERVO_COUNT];
        readonly int[] servoSent = { -1, -1, -1 };     // последний отправленный угол
        System.Windows.Forms.Timer servoTimer;

        void AddServoSliders()
        {
            var gb = new GroupBox
            {
                Name = "servo_gp",
                Text = "Захват шприцов, °",
                Font = new Font("Segoe UI", 12f),
                Size = new Size(520, 70 + SERVO_COUNT * 70),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            };
            gb.Location = new Point(ClientSize.Width - gb.Width - 14, ClientSize.Height - gb.Height - 14);

            for (int i = 0; i < SERVO_COUNT; i++)
            {
                int y = 35 + i * 70;
                var cap = new Label { Text = "Шприц " + (i + 1), AutoSize = false, Size = new Size(95, 30), Location = new Point(10, y + 8) };
                var bar = new TrackBar
                {
                    Minimum = 0,
                    Maximum = 180,
                    Value = 90,
                    TickFrequency = 15,
                    SmallChange = 1,
                    LargeChange = 15,
                    Size = new Size(330, 45),
                    Location = new Point(105, y),
                    Tag = i,
                };
                var val = new Label { Text = "90°", AutoSize = false, Size = new Size(70, 30), Location = new Point(440, y + 8), TextAlign = ContentAlignment.MiddleRight };
                bar.ValueChanged += (sender, e) =>
                {
                    var tb = (TrackBar)sender;
                    servoLabels[(int)tb.Tag].Text = tb.Value + "°";
                };
                servoBars[i] = bar;
                servoLabels[i] = val;
                gb.Controls.Add(cap);
                gb.Controls.Add(bar);
                gb.Controls.Add(val);
            }
            Controls.Add(gb);
            gb.BringToFront();
            AddLaserPanel(gb);

            // При перетаскивании слайдер даёт десятки событий — отправляем не чаще 20 раз в секунду,
            // и только если угол изменился.
            servoTimer = new System.Windows.Forms.Timer { Interval = 50 };
            servoTimer.Tick += (sender, e) =>
            {
                if (ConnectionData.Value == null || !ConnectionData.Value.client.Connected) return;
                for (int i = 0; i < SERVO_COUNT; i++)
                {
                    var v = servoBars[i].Value;
                    if (v == servoSent[i]) continue;
                    // первое значение не шлём само по себе: до движения слайдера серво стоит как стоял
                    if (servoSent[i] == -1 && v == 90 && !servoBars[i].Focused) continue;
                    ConnectionData.Value.SetServoAngle(i, v);
                    servoSent[i] = v;
                }
            };
            servoTimer.Start();
        }

        //---------------- Fabion: лучи лазерной системы калибровки сопла ----------------
        // Датчики на PB8 / PB9: 1 — луч цел, 0 — луч перекрыт (например, соплом).
        readonly Label[] laserBoxes = new Label[2];
        void AddLaserPanel(GroupBox servoGb)
        {
            var gb = new GroupBox
            {
                Name = "laser_gp",
                Text = "Лазерная система",
                Font = new Font("Segoe UI", 12f),
                Size = new Size(servoGb.Width, 75),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            };
            gb.Location = new Point(servoGb.Left, servoGb.Top - gb.Height - 8);
            for (int i = 0; i < 2; i++)
            {
                var cap = new Label { Text = "Луч " + (i + 1), AutoSize = false, Size = new Size(70, 30), Location = new Point(10 + i * 255, 33) };
                var box = new Label
                {
                    Text = "—",
                    AutoSize = false,
                    Size = new Size(165, 30),
                    Location = new Point(80 + i * 255, 30),
                    TextAlign = ContentAlignment.MiddleCenter,
                    BorderStyle = BorderStyle.FixedSingle,
                    BackColor = SystemColors.ControlLight,
                };
                laserBoxes[i] = box;
                gb.Controls.Add(cap);
                gb.Controls.Add(box);
            }
            Controls.Add(gb);
            gb.BringToFront();
        }
        void UpdateLaserPanel()
        {
            if (ConnectionData.Value == null || laserBoxes[0] == null) return;
            var st = ConnectionData.Value.State;
            bool fresh = ConnectionData.Value.client.Connected && (DateTime.Now - st.LastUpdate).TotalSeconds < 2;
            for (int i = 0; i < 2; i++)
            {
                string text; Color c;
                if (!fresh) { text = "нет данных"; c = SystemColors.ControlLight; }
                else if (st.Lasers[i]) { text = "цел"; c = Color.LightGreen; }
                else { text = "ПЕРЕКРЫТ"; c = Color.Red; }
                if (laserBoxes[i].Text != text) laserBoxes[i].Text = text;
                if (laserBoxes[i].BackColor != c) laserBoxes[i].BackColor = c;
            }
        }

        // Fabion: раскладка меток координат. Вызывается в конструкторе и после смены языка
        // (ChangeFormLanguage заново применяет ресурсы и вернул бы старое положение).
        void FabionLayout()
        {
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
        const int SYR_END_TRIGGERED_LEVEL = 0;
        readonly PictureBox[] pistUpper = new PictureBox[3];
        readonly PictureBox[] pistLower = new PictureBox[3];
        void AddPistonEndstopMarks()
        {
            var groups = new[] { S1GB, S2GB, S3GB };
            var pistBtn = new[] { JogS1PistPos, JogS2PistPos, JogS3PistPos };
            var zUpper = new[] { ZS1RL, ZS2RL, ZS3RL };
            var zLower = new[] { ZS1LL, ZS2LL, ZS3LL };
            for (int i = 0; i < 3; i++)
            {
                pistUpper[i] = new PictureBox { BackColor = SystemColors.ControlLight, Size = zUpper[i].Size, Location = new Point(pistBtn[i].Left, zUpper[i].Top), TabStop = false };
                pistLower[i] = new PictureBox { BackColor = SystemColors.ControlLight, Size = zLower[i].Size, Location = new Point(pistBtn[i].Left, zLower[i].Top), TabStop = false };
                groups[i].Controls.Add(pistUpper[i]);
                groups[i].Controls.Add(pistLower[i]);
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
            UpdateLaserPanel();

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