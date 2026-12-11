using System;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Globalization;
using Active_Directory_Worker.Interfaces;
using System.IO;
using System.Threading.Tasks;
using System.Reflection.Emit;
using Label = System.Windows.Forms.Label;

namespace BTP
{
    public partial class Main_frm : Form, ILanguageChangable
    {
        private Thread MotorStateThr;
        int[] axes;
        int programm_buffer;

        private System.Threading.Timer _timer;
        private bool _isRunning = false;
        private readonly SynchronizationContext _uiContext;


        public Main_frm()
        {
            InitializeComponent();

            // Инициализация форм
            Manual = new Manual_frm();
            Program = new Program_frm();
            Auto = new Auto_frm();
            Diagnostics = new Diagnostics_frm();
            Settings = new Settings_frm();
            SelectDrv = new SelectDriver_frm();
            //Camera1frm = new Camera1_frm();
            Printhead1 = new Printhead_frm();

            _uiContext = SynchronizationContext.Current;


            //Camera2frm = new Camera2_frm();
            HideUnusedButtons();
            AddTrajGenButton();
            AddTemperaturePanel();
            AddPrintFactorsPanel();
            SetupStatusStrip();
        }

        // Fabion: убраны кнопки «Настройки», «Диагностика», «Автомат» и «Сброс»
        // (окна остаются в программе, просто не открываются с панели)
        readonly System.Collections.Generic.HashSet<Control> hiddenMainBtns = new System.Collections.Generic.HashSet<Control>();
        void HideUnusedButtons()
        {
            foreach (Control c in new Control[] { SettingsBtn, DiagnosticsBtn, AutoBtn, ResetBtn })
            {
                c.Visible = false;
                hiddenMainBtns.Add(c);
            }
        }

        // Fabion: опрос состояния шлюза 10 раз в секунду, обновление окон, переподключение
        DateTime _lastReconnect = DateTime.MinValue;
        private void StartPeriodicOperation()
        {
            if (_isRunning || Manual == null || Manual.IsDisposed) return;
            _isRunning = true;
            _timer = new System.Threading.Timer(state =>
            {
                try
                {
                    var ch = ConnectionData.Value;
                    if (ch == null) return;
                    if (!ch.client.Connected && (DateTime.Now - _lastReconnect).TotalSeconds > 3)
                    {
                        _lastReconnect = DateTime.Now;
                        ch.Connect();
                    }
                    ch.UpdateConnectionData();
                    _uiContext.Post(UpdateDependentFormLabel, ch.StatusText());
                }
                catch (Exception ex) { Console.WriteLine("Опрос шлюза: " + ex.Message); }
            }, null, 0, 100);
        }

        private void UpdateDependentFormLabel(object state)
        {
            var text = state as string;
            if (text == null) return;
            this.Text = "BTP Fabion — " + text;
            if (Manual != null && !Manual.IsDisposed) Manual.UpdateLabelSafe(text);
            UpdateTemperaturePanel();
            UpdateStatusStrip(text);
            try
            {
                if (CallBackMy2.callbackEventHandler != null && Manual != null && Manual.Visible) CallBackMy2.callbackEventHandler("");
                if (CallBackMy3.callbackEventHandler != null && Auto != null && Auto.Visible) CallBackMy3.callbackEventHandler("");
                if (CallBackMy5.callbackEventHandler != null && Diagnostics != null && Diagnostics.Visible) CallBackMy5.callbackEventHandler("");
            }
            catch (Exception ex) { Console.WriteLine("Обновление окон: " + ex.Message); }
        }

        // Асинхронная операция
        private async Task<string> SomeAsyncOperation()
        {
            // Имитация асинхронной работы (например, получение данных)
            // await Task.Delay(100);
            var res = await ConnectionData.Value.device.GetCurStatusAsync();   // Fabion: строка состояния
            // Пример данных - можно заменить на реальную логику
            //int randomValue = new Random().Next(1, 100);
            return res;
        }

        //Camera1_frm Camera1frm;
        //Camera2_frm Camera2frm;

        // Подключение библиотек ACS Motion Control
        //public SPIIPLUSCOM660Lib.Channel ConnectionData.Value;      

        // Обработка кнопок управления
        // Кнопка завершения работы
        private void ExitBtn_Click(object sender, EventArgs e)
        {
            //ConnectionData.Value.device.        
            Close();
        }

        // Кнопка ручного режима работы
        private void ManualBtn_Click(object sender, EventArgs e)
        {
            //Camera1frm.Hide();
            Program.Hide();
            Auto.Hide();
            Settings.Hide();
            Diagnostics.Hide();
            Printhead1.Hide(); HideTrajGen();
            Manual.Show(this);
            //Camera1frm.Show(Manual);
            // Camera2frm.Show(Manual);
            ManualBtn.Enabled = false;
            ProgramBtn.Enabled = true;
            AutoBtn.Enabled = true;
            SettingsBtn.Enabled = true;
            DiagnosticsBtn.Enabled = true;
            StartBtn.Enabled = true;
            StopBtn.Enabled = true;
            PauseBtn.Enabled = true;
            ResetBtn.Enabled = true;
            //PrintheadBtn.Enabled = true;
            //PrintheadBtn.Enabled = false;

        }
        // Кнопка работы по программе
        private void ProgramBtn_Click(object sender, EventArgs e)
        {
            Auto.Hide();
            Settings.Hide();
            Diagnostics.Hide();
            Manual.Hide();
            //Camera1frm.Hide();
            //Camera2frm.Hide();
            Program.Show(this);
            Printhead1.Hide(); HideTrajGen();
            ManualBtn.Enabled = true;
            ProgramBtn.Enabled = false;
            AutoBtn.Enabled = true;
            SettingsBtn.Enabled = true;
            DiagnosticsBtn.Enabled = true;
            StartBtn.Enabled = true;
            StopBtn.Enabled = true;
            PauseBtn.Enabled = true;
            ResetBtn.Enabled = true;
            //PrintheadBtn.Enabled = true;
            //PrintheadBtn.Enabled = false;
        }
        // Кнопка автоматического режима 
        private void AutoBtn_Click(object sender, EventArgs e)
        {
            //Camera1frm.Hide();
            Settings.Hide();
            Diagnostics.Hide();
            Manual.Hide();
            Program.Hide();
            Auto.Show(this);
            //Camera1frm.Show(Auto);
            Printhead1.Hide(); HideTrajGen();
            // Camera2frm.Show(Auto);
            ManualBtn.Enabled = true;
            ProgramBtn.Enabled = true;
            AutoBtn.Enabled = false;
            SettingsBtn.Enabled = true;
            DiagnosticsBtn.Enabled = true;
            StartBtn.Enabled = true;
            StopBtn.Enabled = true;
            PauseBtn.Enabled = true;
            ResetBtn.Enabled = true;
            //PrintheadBtn.Enabled = true;
            //PrintheadBtn.Enabled = false;
        }
        // Кнопка настроек
        private void SettingsBtn_Click(object sender, EventArgs e)
        {
            Diagnostics.Hide();
            Manual.Hide();
            Program.Hide();
            Auto.Hide();
            //Camera1frm.Hide();
            Printhead1.Hide(); HideTrajGen();
            //Camera2frm.Hide();
            Settings.Show(this);
            ManualBtn.Enabled = true;
            ProgramBtn.Enabled = true;
            AutoBtn.Enabled = true;
            SettingsBtn.Enabled = false;
            DiagnosticsBtn.Enabled = true;
            StartBtn.Enabled = false;
            StopBtn.Enabled = false;
            PauseBtn.Enabled = false;
            ResetBtn.Enabled = false;
            //PrintheadBtn.Enabled = true;
            //PrintheadBtn.Enabled = false;
        }
        // Кнопка диагностики
        private void DiagnosticsBtn_Click(object sender, EventArgs e)
        {
            Manual.Hide();
            Program.Hide();
            Auto.Hide();
            Settings.Hide();
            //Camera1frm.Hide();
            Printhead1.Hide(); HideTrajGen();
            //Camera2frm.Hide();
            Diagnostics.Show(this);
            ManualBtn.Enabled = true;
            ProgramBtn.Enabled = true;
            AutoBtn.Enabled = true;
            SettingsBtn.Enabled = true;
            DiagnosticsBtn.Enabled = false;
            StartBtn.Enabled = true;
            StopBtn.Enabled = true;
            PauseBtn.Enabled = true;
            ResetBtn.Enabled = true;
            //PrintheadBtn.Enabled = true;
            //PrintheadBtn.Enabled = false;
        }
        private void PrintheadBtn_Click(object sender, EventArgs e)
        {
            //Camera1frm.Hide();
            Program.Hide();
            Auto.Hide();
            Settings.Hide();
            Diagnostics.Hide();
            Printhead1.Show(this);
            Manual.Hide();
            //Camera1frm.Show(Manual);
            // Camera2frm.Show(Manual);
            ManualBtn.Enabled = true;
            ProgramBtn.Enabled = true;
            AutoBtn.Enabled = true;
            SettingsBtn.Enabled = true;
            DiagnosticsBtn.Enabled = true;
            StartBtn.Enabled = true;
            StopBtn.Enabled = true;
            PauseBtn.Enabled = true;
            ResetBtn.Enabled = true;
            //PrintheadBtn.Enabled = false;
        }

        // Обработчик ошибок ACS
        private void ErorMsg(COMException Ex)
        {
            string Str = "Error from " + Ex.Source + "\n\r";
            Str = Str + Ex.Message + "\n\r";
            Str = Str + "HRESULT:" + String.Format("0x{0:X}", (Ex.ErrorCode));
            MessageBox.Show(Str, "EnableEvent");
        }

        // Запуск референцирования по осям X, Y и камерам
        private void FindHome()
        {
            if (ConnectionData.bConnected)
            {
                ConnectionData.Value.RunBuffer(ConnectionData.Value.ACSC_BUFFER_0);
                ConnectionData.Value.RunBuffer(ConnectionData.Value.ACSC_BUFFER_9);
                ConnectionData.Value.RunBuffer(ConnectionData.Value.ACSC_BUFFER_8);
                // ConnectionData.Value.RunBuffer(ConnectionData.Value.ACSC_BUFFER_4);
            }
        }

        // Обработка диаметров и прочей статической информации 
        private void SendDiam()
        {
            ConnectionData.Value.xy_vel = ConnectionData.SetXYVel * 60;
            ConnectionData.Value.z_vel = ConnectionData.SetZVel * 60;
            ConnectionData.Value.e_vel = ConnectionData.SetPtVel * 60;
            // Задание начальных скоростей
            /* ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_0, ConnectionData.SetXYVel);
             ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_1, ConnectionData.SetXYVel);
             ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_2, ConnectionData.SetZVel);
             ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_3, ConnectionData.SetZVel);
             ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_4, ConnectionData.SetZVel);
             ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_5, ConnectionData.SetZVel);
             ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_6, ConnectionData.SetZVel);
             ConnectionData.Value.SetVelocity(ConnectionData.Value.ACSC_AXIS_7, ConnectionData.SetPtVel);

             // Запись диаметров
             ConnectionData.Value.WriteVariable(ConnectionData.S1Diameter, "S1Diameter", ConnectionData.Value.ACSC_NONE);
             ConnectionData.Value.WriteVariable(ConnectionData.S2Diameter, "S2Diameter", ConnectionData.Value.ACSC_NONE);
             ConnectionData.Value.WriteVariable(ConnectionData.S3Diameter, "S3Diameter", ConnectionData.Value.ACSC_NONE);

             ConnectionData.Value.WriteVariable(ConnectionData.X_Laser_offset, "X_Laser_offset", ConnectionData.Value.ACSC_NONE);
             ConnectionData.Value.WriteVariable(ConnectionData.Y_Laser_offset, "Y_Laser_offset", ConnectionData.Value.ACSC_NONE);
             ConnectionData.Value.WriteVariable(ConnectionData.Z_Laser_offset, "Z_Laser_offset", ConnectionData.Value.ACSC_NONE);

             ConnectionData.Value.WriteVariable(ConnectionData.HomeVelocityX,    "VelX", ConnectionData.Value.ACSC_BUFFER_4);
             ConnectionData.Value.WriteVariable(ConnectionData.HomeVelocityY,    "VelY", ConnectionData.Value.ACSC_BUFFER_4);
             ConnectionData.Value.WriteVariable(ConnectionData.HomeVelocityCam,  "VelCam", ConnectionData.Value.ACSC_BUFFER_4);
             ConnectionData.Value.WriteVariable(ConnectionData.HomeVelocityZ,    "Veloc", ConnectionData.Value.ACSC_BUFFER_4);

             Console.WriteLine("after send_vel");
             // Системые переменные
             ConnectionData.Value.WriteVariable(0.01, "XSEGRMIN", ConnectionData.Value.ACSC_NONE);*/
        }

        // Загрузка данных при старте из файла+-
        private void LoadData()
        {
            string Path = Application.StartupPath + "\\Data\\Settings.dll";
            INIManager manager = new INIManager(Path);

            // IP адрес контроллера
            ConnectionData.ControllerIP = manager.GetPrivateString("System", "IPAddress");
            // Чтение максимальных скоростей
            ConnectionData.MaxXYVel = Convert.ToDouble(manager.GetPrivateString("Velocity", "XYVelocity"));
            ConnectionData.MaxZVel = Convert.ToDouble(manager.GetPrivateString("Velocity", "ZVelocity"));
            ConnectionData.MaxPtVel = Convert.ToDouble(manager.GetPrivateString("Velocity", "PtVelocity"));
            ConnectionData.MaxPFVel = Convert.ToDouble(manager.GetPrivateString("Velocity", "PFVelocity"));
            ConnectionData.MaxCTVel = Convert.ToDouble(manager.GetPrivateString("Velocity", "CTVelocity"));
            ConnectionData.MaxCBVel = Convert.ToDouble(manager.GetPrivateString("Velocity", "CBVelocity"));



            // Скорости поиска нулевой точки
            ConnectionData.HomeVelocityX = Convert.ToDouble(manager.GetPrivateString("Homing", "HomeVelocityX"));
            ConnectionData.HomeVelocityY = Convert.ToDouble(manager.GetPrivateString("Homing", "HomeVelocityY"));
            ConnectionData.HomeVelocityZ = Convert.ToDouble(manager.GetPrivateString("Homing", "HomeVelocityZ"));
            ConnectionData.HomeVelocityCam = Convert.ToDouble(manager.GetPrivateString("Homing", "HomeVelocityCam"));

            // Чтение установленных при последнем запуске программы скоростей
            ConnectionData.SetXYVel = Convert.ToDouble(manager.GetPrivateString("Dynamic", "XYVeloc"));
            ConnectionData.SetZVel = Convert.ToDouble(manager.GetPrivateString("Dynamic", "ZVeloc"));
            ConnectionData.SetPtVel = Convert.ToDouble(manager.GetPrivateString("Dynamic", "PtVeloc"));
            ConnectionData.SetPFVel = Convert.ToDouble(manager.GetPrivateString("Dynamic", "PFVeloc"));
            ConnectionData.SetCTVel = Convert.ToDouble(manager.GetPrivateString("Dynamic", "CTVeloc"));
            ConnectionData.SetCBVel = Convert.ToDouble(manager.GetPrivateString("Dynamic", "CBVeloc"));

            // Чтение диаметров и других данных
            ConnectionData.S1Diameter = Convert.ToDouble(manager.GetPrivateString("Data", "S1Diameter"));
            ConnectionData.S2Diameter = Convert.ToDouble(manager.GetPrivateString("Data", "S2Diameter"));
            ConnectionData.S3Diameter = Convert.ToDouble(manager.GetPrivateString("Data", "S3Diameter"));
            ConnectionData.S1ProcDiameter = Convert.ToDouble(manager.GetPrivateString("Data", "S1ProcDiameter"));
            ConnectionData.S2ProcDiameter = Convert.ToDouble(manager.GetPrivateString("Data", "S2ProcDiameter"));
            ConnectionData.S3ProcDiameter = Convert.ToDouble(manager.GetPrivateString("Data", "S3ProcDiameter"));
            ConnectionData.PF1Diameter = Convert.ToDouble(manager.GetPrivateString("Data", "PF1Diameter"));
            ConnectionData.PF2Diameter = Convert.ToDouble(manager.GetPrivateString("Data", "PF2Diameter"));
            ConnectionData.PfMix = Convert.ToDouble(manager.GetPrivateString("Data", "PFValue"));
            ConnectionData.PetriDishDiam = Convert.ToDouble(manager.GetPrivateString("Data", "PetriDishDiam"));
            ConnectionData.WellNum = Convert.ToDouble(manager.GetPrivateString("Data", "WellCount"));


            ConnectionData.com_main = manager.GetPrivateString("Data", "com_main");
            ConnectionData.com_sup = manager.GetPrivateString("Data", "com_sup");

            //ConnectionData.X_Laser_offset = Convert.ToDouble(manager.GetPrivateString("Data", "X_Laser_offset"));
            //ConnectionData.Y_Laser_offset = Convert.ToDouble(manager.GetPrivateString("Data", "Y_Laser_offset"));
            //ConnectionData.Z_Laser_offset = Convert.ToDouble(manager.GetPrivateString("Data", "Z_Laser_offset"));
            ConnectionData.X_Laser_offset = 67.76;
            ConnectionData.Y_Laser_offset = 73.24;
            ConnectionData.Z_Laser_offset = -5.51;
            //Чтение параметров для камеры
            ConnectionData.Camera1SN = manager.GetPrivateString("Cameras", "SerialNumberCam1");
            ConnectionData.Camera2SN = manager.GetPrivateString("Cameras", "SerialNumberCam2");
            ConnectionData.ScaleCam1 = Convert.ToDouble(manager.GetPrivateString("Cameras", "ScaleCam1"));
            ConnectionData.ScaleCam2 = Convert.ToDouble(manager.GetPrivateString("Cameras", "ScaleCam2"));
            ConnectionData.Camera2XStrokeMax = Convert.ToDouble(manager.GetPrivateString("Cameras", "Camera2XStrokeMax"));
            ConnectionData.Camera2YStrokeMax = Convert.ToDouble(manager.GetPrivateString("Cameras", "Camera2YStrokeMax"));
            ConnectionData.Camera1ZoomStrokeMax = Convert.ToDouble(manager.GetPrivateString("Cameras", "Camera1ZoomStroke"));

            //Смещения по осям
            ConnectionData.XOffset = Convert.ToDouble(manager.GetPrivateString("Offsets", "XOffset"));
            ConnectionData.YOffset = Convert.ToDouble(manager.GetPrivateString("Offsets", "YOffset"));
            ConnectionData.ZS1Offset = Convert.ToDouble(manager.GetPrivateString("Offsets", "ZS1Offset"));
            ConnectionData.ZS2Offset = Convert.ToDouble(manager.GetPrivateString("Offsets", "ZS2Offset"));
            ConnectionData.ZS3Offset = Convert.ToDouble(manager.GetPrivateString("Offsets", "ZS3Offset"));
            ConnectionData.ZSpOffset = Convert.ToDouble(manager.GetPrivateString("Offsets", "ZSPOffset"));
            ConnectionData.ZPFOffset = Convert.ToDouble(manager.GetPrivateString("Offsets", "ZPFOffset"));

            // Параметры калибровки
            ConnectionData.CalDistanceX = Convert.ToDouble(manager.GetPrivateString("Calibrate", "DistanceX"));
            ConnectionData.CalDistanceY = Convert.ToDouble(manager.GetPrivateString("Calibrate", "DistanceY"));
            ConnectionData.CalDistanceZ = Convert.ToDouble(manager.GetPrivateString("Calibrate", "DistanceZ"));
            ConnectionData.CalVelocityX = Convert.ToDouble(manager.GetPrivateString("Calibrate", "VelocityX"));
            ConnectionData.CalVelocityY = Convert.ToDouble(manager.GetPrivateString("Calibrate", "VelocityY"));
            ConnectionData.CalVelocityZ = Convert.ToDouble(manager.GetPrivateString("Calibrate", "VelocityZ"));
            ConnectionData.ZXaxis = Convert.ToDouble(manager.GetPrivateString("Calibrate", "ZXaxis"));
            ConnectionData.ZYaxis = Convert.ToDouble(manager.GetPrivateString("Calibrate", "ZYaxis"));
            ConnectionData.UXaxis = Convert.ToDouble(manager.GetPrivateString("Calibrate", "UXaxis"));
            ConnectionData.UYaxis = Convert.ToDouble(manager.GetPrivateString("Calibrate", "UYaxis"));
            ConnectionData.VXaxis = Convert.ToDouble(manager.GetPrivateString("Calibrate", "VXaxis"));
            ConnectionData.VYaxis = Convert.ToDouble(manager.GetPrivateString("Calibrate", "VYaxis"));
            ConnectionData.AXaxis = Convert.ToDouble(manager.GetPrivateString("Calibrate", "AXaxis"));
            ConnectionData.AYaxis = Convert.ToDouble(manager.GetPrivateString("Calibrate", "AYaxis"));
            ConnectionData.WXaxis = Convert.ToDouble(manager.GetPrivateString("Calibrate", "WXaxis"));
            ConnectionData.WYaxis = Convert.ToDouble(manager.GetPrivateString("Calibrate", "WYaxis"));
            ConnectionData.AccuracySelect = Convert.ToInt16(manager.GetPrivateString("Calibrate", "AccuracySel"));
            ConnectionData.Accuracy1 = Convert.ToDouble(manager.GetPrivateString("Calibrate", "Accuracy1"));
            ConnectionData.Accuracy2 = Convert.ToDouble(manager.GetPrivateString("Calibrate", "Accuracy2"));

            // Параметры Preeflow
            ConnectionData.PreeflowDiam = Convert.ToDouble(manager.GetPrivateString("Preeflow", "PFDiameter"));

            // Расстояние до чаши
            ConnectionData.PetriX = Convert.ToDouble(manager.GetPrivateString("PetriDistances", "PetriX"));
            ConnectionData.PetriY = Convert.ToDouble(manager.GetPrivateString("PetriDistances", "PetriY"));

            // Параметры рабочего нуля
            ConnectionData.ZeroHead = Convert.ToInt32(manager.GetPrivateString("ZeroPoints", "ZeroHead"));
            ConnectionData.XZero = Convert.ToDouble(manager.GetPrivateString("ZeroPoints", "XZero"));
            ConnectionData.YZero = Convert.ToDouble(manager.GetPrivateString("ZeroPoints", "YZero"));
            ConnectionData.ZZero = Convert.ToDouble(manager.GetPrivateString("ZeroPoints", "ZZero"));
            ConnectionData.OffsetXZero = Convert.ToDouble(manager.GetPrivateString("ZeroPoints", "OffsetXZero"));
            ConnectionData.OffsetYZero = Convert.ToDouble(manager.GetPrivateString("ZeroPoints", "OffsetYZero"));
            ConnectionData.OffsetZZero = Convert.ToDouble(manager.GetPrivateString("ZeroPoints", "OffsetZZero"));

            //label1.Text = ConnectionData.SetXYVel.ToString();

            ConnectionData.zoom = Convert.ToInt32(manager.GetPrivateString("Printhead", "zoom"));
            ConnectionData.focus = Convert.ToInt32(manager.GetPrivateString("Printhead", "focus"));

            ConnectionData.obr1 = manager.GetPrivateString("Printhead", "obr1");
            ConnectionData.obr2 = manager.GetPrivateString("Printhead", "obr2");
            ConnectionData.obr3 = manager.GetPrivateString("Printhead", "obr3");
            ConnectionData.obr4 = manager.GetPrivateString("Printhead", "obr4");

            ConnectionData.Ard1 = manager.GetPrivateString("Printhead", "Ard1");
            ConnectionData.Ard2 = manager.GetPrivateString("Printhead", "Ard2");
            ConnectionData.Ard3 = manager.GetPrivateString("Printhead", "Ard3");
            ConnectionData.Ard4 = manager.GetPrivateString("Printhead", "Ard4");
            ConnectionData.Ard5 = manager.GetPrivateString("Printhead", "Ard5");
            ConnectionData.Ard6 = manager.GetPrivateString("Printhead", "Ard6");
        }

        // Сохранение данных при выходе из программы
        private void SaveData()
        {
            string Path = Application.StartupPath + "\\Data\\Settings.dll";
            INIManager manager = new INIManager(Path);
            // IP адрес контроллера
            //  manager.WritePrivateString("System", "IPAddress", ConnectionData.ControllerIP);

            // Максимальные скорости
            manager.WritePrivateString("Velocity", "XYVelocity", ConnectionData.MaxXYVel.ToString());
            manager.WritePrivateString("Velocity", "ZVelocity", ConnectionData.MaxZVel.ToString());
            manager.WritePrivateString("Velocity", "PtVelocity", ConnectionData.MaxPtVel.ToString());
            manager.WritePrivateString("Velocity", "PFVelocity", ConnectionData.MaxPFVel.ToString());
            manager.WritePrivateString("Velocity", "CTVelocity", ConnectionData.MaxCTVel.ToString());
            manager.WritePrivateString("Velocity", "CBVelocity", ConnectionData.MaxCBVel.ToString());

            // Скорости поиска нулевой точки
            manager.WritePrivateString("Homing", "HomeVelocityX", ConnectionData.HomeVelocityX.ToString());
            manager.WritePrivateString("Homing", "HomeVelocityY", ConnectionData.HomeVelocityY.ToString());
            manager.WritePrivateString("Homing", "HomeVelocityZ", ConnectionData.HomeVelocityZ.ToString());
            manager.WritePrivateString("Homing", "HomeVelocityCam", ConnectionData.HomeVelocityCam.ToString());

            // Установленные скорости.
            manager.WritePrivateString("Dynamic", "XYVeloc", ConnectionData.SetXYVel.ToString());
            manager.WritePrivateString("Dynamic", "ZVeloc", ConnectionData.SetZVel.ToString());
            manager.WritePrivateString("Dynamic", "PtVeloc", ConnectionData.SetPtVel.ToString());
            manager.WritePrivateString("Dynamic", "PFVeloc", ConnectionData.SetPFVel.ToString());
            manager.WritePrivateString("Dynamic", "CTVeloc", ConnectionData.SetCTVel.ToString());
            manager.WritePrivateString("Dynamic", "CBVeloc", ConnectionData.SetCBVel.ToString());

            //Диаметры и прочие данные
            manager.WritePrivateString("Data", "S1Diameter", ConnectionData.S1Diameter.ToString());
            manager.WritePrivateString("Data", "S2Diameter", ConnectionData.S2Diameter.ToString());
            manager.WritePrivateString("Data", "S3Diameter", ConnectionData.S3Diameter.ToString());
            manager.WritePrivateString("Data", "S1ProcDiameter", ConnectionData.S1ProcDiameter.ToString());
            manager.WritePrivateString("Data", "S2ProcDiameter", ConnectionData.S2ProcDiameter.ToString());
            manager.WritePrivateString("Data", "S3ProcDiameter", ConnectionData.S3ProcDiameter.ToString());
            manager.WritePrivateString("Data", "PF1Diameter", ConnectionData.PF1Diameter.ToString());
            manager.WritePrivateString("Data", "PF2Diameter", ConnectionData.PF2Diameter.ToString());
            manager.WritePrivateString("Data", "PFValue", ConnectionData.PfMix.ToString());
            manager.WritePrivateString("Data", "PetriDishDiam", ConnectionData.PetriDishDiam.ToString());
            manager.WritePrivateString("Data", "WellCount", ConnectionData.WellNum.ToString());

            manager.WritePrivateString("Data", "X_Laser_offset", ConnectionData.X_Laser_offset.ToString());
            manager.WritePrivateString("Data", "Y_Laser_offset", ConnectionData.Y_Laser_offset.ToString());
            manager.WritePrivateString("Data", "Z_Laser_offset", ConnectionData.Z_Laser_offset.ToString());

            manager.WritePrivateString("Data", "com_main", ConnectionData.com_main.ToString());
            manager.WritePrivateString("Data", "com_sup", ConnectionData.com_sup.ToString());
            // Параметры для камер
            manager.WritePrivateString("Cameras", "SerialNumberCam1", ConnectionData.Camera1SN);
            manager.WritePrivateString("Cameras", "SerialNumberCam2", ConnectionData.Camera2SN);
            manager.WritePrivateString("Cameras", "ScaleCam1", ConnectionData.ScaleCam1.ToString());
            manager.WritePrivateString("Cameras", "ScaleCam2", ConnectionData.ScaleCam2.ToString());
            manager.WritePrivateString("Cameras", "Camera2XStrokeMax", ConnectionData.Camera2XStrokeMax.ToString());
            manager.WritePrivateString("Cameras", "Camera2YStrokeMax", ConnectionData.Camera2YStrokeMax.ToString());
            manager.WritePrivateString("Cameras", "Camera1ZoomStroke", ConnectionData.Camera1ZoomStrokeMax.ToString());

            // Смещения по осям
            manager.WritePrivateString("Offsets", "XOffset", ConnectionData.XOffset.ToString());
            manager.WritePrivateString("Offsets", "YOffset", ConnectionData.YOffset.ToString());
            manager.WritePrivateString("Offsets", "ZS1Offset", ConnectionData.ZS1Offset.ToString());
            manager.WritePrivateString("Offsets", "ZS2Offset", ConnectionData.ZS2Offset.ToString());
            manager.WritePrivateString("Offsets", "ZS3Offset", ConnectionData.ZS3Offset.ToString());
            manager.WritePrivateString("Offsets", "ZSPOffset", ConnectionData.ZSpOffset.ToString());
            manager.WritePrivateString("Offsets", "ZPFOffset", ConnectionData.ZPFOffset.ToString());

            // Параметры калибровки
            manager.WritePrivateString("Calibrate", "DistanceX", ConnectionData.CalDistanceX.ToString());
            manager.WritePrivateString("Calibrate", "DistanceY", ConnectionData.CalDistanceY.ToString());
            manager.WritePrivateString("Calibrate", "DistanceZ", ConnectionData.CalDistanceZ.ToString());
            manager.WritePrivateString("Calibrate", "VelocityX", ConnectionData.CalVelocityX.ToString());
            manager.WritePrivateString("Calibrate", "VelocityY", ConnectionData.CalVelocityY.ToString());
            manager.WritePrivateString("Calibrate", "VelocityZ", ConnectionData.CalVelocityZ.ToString());
            manager.WritePrivateString("Calibrate", "ZXaxis", ConnectionData.ZXaxis.ToString());
            manager.WritePrivateString("Calibrate", "ZYaxis", ConnectionData.ZYaxis.ToString());
            manager.WritePrivateString("Calibrate", "UXaxis", ConnectionData.UXaxis.ToString());
            manager.WritePrivateString("Calibrate", "UYaxis", ConnectionData.UYaxis.ToString());
            manager.WritePrivateString("Calibrate", "VXaxis", ConnectionData.VXaxis.ToString());
            manager.WritePrivateString("Calibrate", "VYaxis", ConnectionData.VYaxis.ToString());
            manager.WritePrivateString("Calibrate", "AXaxis", ConnectionData.AXaxis.ToString());
            manager.WritePrivateString("Calibrate", "AYaxis", ConnectionData.AYaxis.ToString());
            manager.WritePrivateString("Calibrate", "WXaxis", ConnectionData.WXaxis.ToString());
            manager.WritePrivateString("Calibrate", "WYaxis", ConnectionData.WYaxis.ToString());
            manager.WritePrivateString("Calibrate", "AccuracySel", ConnectionData.AccuracySelect.ToString());
            manager.WritePrivateString("Calibrate", "Accuracy1", ConnectionData.Accuracy1.ToString());
            manager.WritePrivateString("Calibrate", "Accuracy2", ConnectionData.Accuracy2.ToString());

            manager.WritePrivateString("Preeflow", "PFDiameter", ConnectionData.PreeflowDiam.ToString());

            manager.WritePrivateString("PetriDistances", "PetriX", ConnectionData.PetriX.ToString());
            manager.WritePrivateString("PetriDistances", "PetriY", ConnectionData.PetriY.ToString());

            // Параметры рабочего нуля
            manager.WritePrivateString("ZeroPoints", "ZeroHead", ConnectionData.ZeroHead.ToString());
            manager.WritePrivateString("ZeroPoints", "XZero", ConnectionData.XZero.ToString());
            manager.WritePrivateString("ZeroPoints", "YZero", ConnectionData.YZero.ToString());
            manager.WritePrivateString("ZeroPoints", "ZZero", ConnectionData.ZZero.ToString());
            manager.WritePrivateString("ZeroPoints", "OffsetXZero", ConnectionData.OffsetXZero.ToString());
            manager.WritePrivateString("ZeroPoints", "OffsetYZero", ConnectionData.OffsetYZero.ToString());
            manager.WritePrivateString("ZeroPoints", "OffsetZZero", ConnectionData.OffsetZZero.ToString());

            //настройки принтхеда
            /*manager.WritePrivateString("Printhead", "zoom", ConnectionData.zoom.ToString());
            manager.WritePrivateString("Printhead", "focus", ConnectionData.focus.ToString());
            manager.WritePrivateString("Printhead", "obr1", ConnectionData.obr1.ToString());
            manager.WritePrivateString("Printhead", "obr2", ConnectionData.obr2.ToString());
            manager.WritePrivateString("Printhead", "obr3", ConnectionData.obr3.ToString());
            manager.WritePrivateString("Printhead", "obr4", ConnectionData.obr4.ToString());
            manager.WritePrivateString("Printhead", "Ard1", ConnectionData.Ard1.ToString());
            manager.WritePrivateString("Printhead", "Ard2", ConnectionData.Ard2.ToString());
            manager.WritePrivateString("Printhead", "Ard3", ConnectionData.Ard3.ToString());
            manager.WritePrivateString("Printhead", "Ard4", ConnectionData.Ard4.ToString());
            manager.WritePrivateString("Printhead", "Ard5", ConnectionData.Ard5.ToString());
            manager.WritePrivateString("Printhead", "Ard6", ConnectionData.Ard6.ToString());*/

        }

        bool init_bit = false;
        public void startTimer()
        {
            if (ConnectionData.bConnected)
            {
                if (!timer_printer_pos.Enabled)
                {
                    timer_printer_pos.Enabled = true;
                    //ConnectionData.Value.startAutoPos();
                    //ConnectionData.Value.enableExtrud();
                    //ConnectionData.Value.device.sendCommand("G91");
                }
            }
        }
        public int cur_byte_sd_print;

        async Task update_status()
        {
            await ConnectionData.Value.device.GetCurStatusAsync();

        }



        private void timer_printer_pos_Tick(object sender, EventArgs e)
        {
            var res = "";// ConnectionData.Value.device.reseav();

            // ConnectionData.Value.device.GetCurStatusAsync(); 
            /* if (ConnectionData.Value.prog != null && !ConnectionData.Value.prog_loaded)
             {
                 Auto.set_g_code(ConnectionData.Value.prog);
                 ConnectionData.Value.prog_loaded = true;
             }

             if (res != null)
             {
                 if (res.Length != 0)
                 {
                     //Console.Write(res);
                     var res_spl = res.Split('\n');
                     for (int i = 0; i < res_spl.Length; i++)
                     {
                         var res_spl_2 = res_spl[i].Split(' ');
                         if (res_spl_2.Length > 7)
                         {
                             if (res_spl_2[0].Contains("cur_pos"))
                             {
                                 //Console.WriteLine(res_spl[i]);
                                 Manual.set_pos_lab(res_spl_2); 
                             }
                         }
                         if (res_spl_2.Length >= 4)
                         {

                             if (res_spl_2[0].Contains("SD"))
                             {
                                 //Console.WriteLine(res);
                                 var prog = res_spl_2[3].Split('/');
                                 try
                                 {
                                     var cur_pr = Convert.ToInt32(prog[0]);
                                     var all_pr = Convert.ToInt32(prog[1]);
                                     cur_byte_sd_print = cur_pr;
                                     Auto.set_cur_line(cur_pr);
                                     Auto.redraw();
                                    //lab_prog_cur.Text = cur_pr + " from " + all_pr;
                                 }
                                 catch { }
                             }
                         }
                     }
                 }

             }*/
        }



        // Fabion: подключение к шлюзу tcp_to_udp_fabion.
        // com_main — адрес шлюза (по умолчанию 127.0.0.1), com_sup — порт (по умолчанию 62000).
        public async Task SetCommunication()
        {
            int port;
            if (!int.TryParse(ConnectionData.com_sup, out port) || port <= 0) port = 62000;
            var host = "127.0.0.1";
            port = 62000;
            // var host = string.IsNullOrWhiteSpace(ConnectionData.com_main) || ConnectionData.com_main.StartsWith("COM") ? "127.0.0.1" : ConnectionData.com_main;
            if (ConnectionData.Value != null) ConnectionData.Value.client.Close();
            bool started = StartGatewayIfNeeded();
            ConnectionData.Value = new ChanelGateway(host, port);
            var ch = ConnectionData.Value;
            ch.client.OnMessage += msg => Console.WriteLine("[шлюз] " + msg);

            // шлюз только что запущен — ждём, пока он откроет порт (до 30 с), потом подключаемся
            var ok = await Task.Run(() =>
            {
                var until = DateTime.Now.AddSeconds(started ? 30 : 0);
                while (true)
                {
                    if (ch.Connect()) return true;
                    if (DateTime.Now >= until || (gatewayProc != null && gatewayProc.HasExited)) return false;
                    Thread.Sleep(500);
                }
            });
            ConnectionData.bConnected = ok;
            if (!ok) Console.WriteLine("Шлюз " + host + ":" + port + " недоступен — повторю подключение автоматически");
            axes = new int[]
                            {
                             ch.ACSC_AXIS_0,
                             ch.ACSC_AXIS_1,
                             ch.ACSC_AXIS_2,
                             ch.ACSC_AXIS_3,
                             ch.ACSC_AXIS_4,
                             ch.ACSC_AXIS_5,
                             ch.ACSC_AXIS_6,
                             ch.ACSC_AXIS_7,
                             -1
                            };
            StartPeriodicOperation();
            StartPositionUpdates();
        }

        // Fabion: автозапуск шлюза. Ищется в папке serv рядом с программой (tcp_to_udp_fabion.exe или другой exe шлюза),
        // запускается с рабочей папкой serv (там его settings_printer.json). Если шлюз уже запущен — второй не запускается.
        // Запущенный нами шлюз закрывается вместе с программой.
        static System.Diagnostics.Process gatewayProc;
        bool StartGatewayIfNeeded()
        {
            try
            {
                var dir = Path.Combine(Application.StartupPath, "serv");
                if (!Directory.Exists(dir)) { Console.WriteLine("Шлюз: папки " + dir + " нет — запустите шлюз вручную"); return false; }
                var exes = Directory.GetFiles(dir, "*.exe");
                var exe = exes.FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).Equals("tcp_to_udp_fabion", StringComparison.OrdinalIgnoreCase))
                       ?? exes.FirstOrDefault(f => Path.GetFileName(f).IndexOf("tcp_to_udp", StringComparison.OrdinalIgnoreCase) >= 0)
                       ?? exes.FirstOrDefault(f => !Path.GetFileName(f).Equals("createdump.exe", StringComparison.OrdinalIgnoreCase));
                if (exe == null) { Console.WriteLine("Шлюз: в " + dir + " нет exe"); return false; }
                var name = Path.GetFileNameWithoutExtension(exe);
                if (System.Diagnostics.Process.GetProcessesByName(name).Length > 0) { Console.WriteLine("Шлюз уже запущен"); return false; }
                gatewayProc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = dir,
                    UseShellExecute = true,
                    WindowStyle = System.Diagnostics.ProcessWindowStyle.Minimized,   // консоль шлюза — свёрнута, сообщения в ней остаются
                });
                Console.WriteLine("Шлюз запущен: " + exe);
                return gatewayProc != null;
            }
            catch (Exception ex) { Console.WriteLine("Шлюз: не удалось запустить — " + ex.Message); return false; }
        }
        static void StopGateway()
        {
            var p = gatewayProc;
            gatewayProc = null;
            if (p == null) return;
            try
            {
                if (p.HasExited) return;
                p.CloseMainWindow();
                if (!p.WaitForExit(2000)) p.Kill();
            }
            catch { }
        }

        // Fabion: координаты в окне «Ручной» — ~100 раз в секунду (отдельно от опроса состояния 10 Гц)
        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint uPeriod);
        Thread _posThread;
        volatile bool _posPending;
        void StartPositionUpdates()
        {
            if (_posThread != null) return;
            try { timeBeginPeriod(1); } catch { }   // Sleep(10) без этого спит ~15,6 мс
            _posThread = new Thread(() =>
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                long next = 0;
                while (!IsDisposed)
                {
                    next += 10;
                    var wait = next - sw.ElapsedMilliseconds;
                    if (wait > 0) Thread.Sleep((int)wait);
                    else next = sw.ElapsedMilliseconds;   // не успели — не копим отставание

                    var m = Manual;
                    if (_posPending || m == null || m.IsDisposed || !m.IsHandleCreated) continue;
                    _posPending = true;   // следующий кадр — только когда интерфейс отрисовал предыдущий
                    try
                    {
                        m.BeginInvoke(new Action(() =>
                        {
                            try { m.UpdatePositions(); }
                            catch (Exception ex) { Console.WriteLine("Координаты: " + ex.Message); }
                            finally { _posPending = false; }
                        }));
                    }
                    catch { _posPending = false; }
                }
            })
            { IsBackground = true, Name = "ui-positions" };
            _posThread.Start();
        }

        // Fabion: окно генерации простых траекторий
        // Работает как остальные окна: занимает то же место, остальные окна скрываются.
        TrajGen_frm TrajGen;
        Button TrajGenBtn;
        private void TrajGenBtn_Click(object sender, EventArgs e)
        {
            if (TrajGen == null || TrajGen.IsDisposed)
            {
                TrajGen = new TrajGen_frm(Program);
                TrajGen.GoToProgram = () => ProgramBtn_Click(this, EventArgs.Empty);
            }
            Manual.Hide();
            Program.Hide();
            Auto.Hide();
            Settings.Hide();
            Diagnostics.Hide();
            Printhead1.Hide();
            TrajGen.Bounds = Manual.Bounds;   // то же место и размер, что у остальных окон
            TrajGen.Show(this);
            TrajGen.BringToFront();
            ManualBtn.Enabled = true;
            ProgramBtn.Enabled = true;
            AutoBtn.Enabled = true;
            SettingsBtn.Enabled = true;
            DiagnosticsBtn.Enabled = true;
            StartBtn.Enabled = true;
            StopBtn.Enabled = true;
            PauseBtn.Enabled = true;
            ResetBtn.Enabled = true;
            TrajGenBtn.Enabled = false;
        }
        void HideTrajGen()
        {
            if (TrajGen != null && !TrajGen.IsDisposed) TrajGen.Hide();
            if (TrajGenBtn != null) TrajGenBtn.Enabled = true;
        }

        void AddTrajGenButton()
        {
            var btn = new Button();
            btn.Name = "TrajGenBtn";
            btn.Text = "ГЕНЕРАТОР";
            // тот же вид, что у остальных кнопок панели
            btn.Size = ProgramBtn.Size;
            btn.Font = ProgramBtn.Font;
            btn.FlatStyle = ProgramBtn.FlatStyle;
            btn.FlatAppearance.BorderColor = ProgramBtn.FlatAppearance.BorderColor;
            btn.FlatAppearance.BorderSize = ProgramBtn.FlatAppearance.BorderSize;
            btn.ForeColor = ProgramBtn.ForeColor;
            btn.BackColor = ProgramBtn.BackColor;
            btn.UseVisualStyleBackColor = ProgramBtn.UseVisualStyleBackColor;
            btn.TextAlign = ProgramBtn.TextAlign;
            // справа от самой правой кнопки панели (кроме «Выход» — она прижата к правому краю)
            int right = 0, top = DiagnosticsBtn.Top;
            foreach (Control ctl in panel1.Controls) if (ctl is Button && ctl != ExitBtn && !hiddenMainBtns.Contains(ctl) && ctl.Right > right) { right = ctl.Right; top = ctl.Top; }
            btn.Location = new Point(right + 6, top);
            btn.Click += TrajGenBtn_Click;
            panel1.Controls.Add(btn);
            TrajGenBtn = btn;
        }

        //---------------- Fabion: температура шприца и стола на главном экране ----------------
        NumericUpDown syrSet, bedSet;
        CheckBox syrOn, bedOn;
        Label syrCur, bedCur;
        System.Windows.Forms.Timer tempSendTimer;
        bool syrDirty, bedDirty;

        void AddTemperaturePanel()
        {
            // место на нижней панели между последней кнопкой и «Выход»
            int left = 0;
            foreach (Control ctl in panel1.Controls) if (ctl != ExitBtn && !hiddenMainBtns.Contains(ctl) && ctl.Right > left) left = ctl.Right;
            left += 12;
            int width = 470;   // справа от неё — панель коэффициентов печати

            var gb = new GroupBox
            {
                Name = "temp_gb",
                Text = "Температура, °C",
                Font = new Font("Segoe UI", 11f),
                Location = new Point(left, 0),
                Size = new Size(width, panel1.Height - 4),
            };

            int rowH = 40, y0 = 24;
            CreateTempRow(gb, y0, "Шприц", ChanelGateway.SYRINGE_T_MIN, ChanelGateway.SYRINGE_T_MAX, 37, 0.5m, out syrSet, out syrOn, out syrCur);
            CreateTempRow(gb, y0 + rowH, "Стол", ChanelGateway.BED_T_MIN, ChanelGateway.BED_T_MAX, 26, 0.1m, out bedSet, out bedOn, out bedCur);

            syrSet.ValueChanged += (o, e) => { if (syrOn.Checked) syrDirty = true; };
            bedSet.ValueChanged += (o, e) => { if (bedOn.Checked) bedDirty = true; };
            syrOn.CheckedChanged += (o, e) => { syrDirty = true; StyleToggle(syrOn); };
            bedOn.CheckedChanged += (o, e) => { bedDirty = true; StyleToggle(bedOn); };

            panel1.Controls.Add(gb);

            // Отправка с задержкой 0,3 с: щелчки по стрелкам уставки не превращаются в поток команд
            tempSendTimer = new System.Windows.Forms.Timer { Interval = 300 };
            tempSendTimer.Tick += (o, e) =>
            {
                var ch = ConnectionData.Value;
                if (ch == null || !ch.client.Connected) return;
                if (syrDirty) { syrDirty = false; ch.SetSyringeTemperature((double)syrSet.Value, syrOn.Checked); }
                if (bedDirty) { bedDirty = false; ch.SetBedTemperature((double)bedSet.Value, bedOn.Checked); }
            };
            tempSendTimer.Start();
        }

        void CreateTempRow(GroupBox gb, int y, string caption, double min, double max, double def, decimal step,
                           out NumericUpDown setNum, out CheckBox on, out Label cur)
        {
            var cap = new Label { Text = caption, AutoSize = false, Size = new Size(70, 30), Location = new Point(10, y + 3) };
            setNum = new NumericUpDown
            {
                Minimum = (decimal)min,
                Maximum = (decimal)max,
                Value = (decimal)def,
                DecimalPlaces = 1,
                Increment = step,
                Size = new Size(80, 30),
                Location = new Point(82, y),
            };
            var range = new Label { Text = min + "–" + max, AutoSize = false, Size = new Size(60, 30), Location = new Point(166, y + 3), ForeColor = Color.Gray };
            on = new CheckBox
            {
                Text = "Выкл",
                Appearance = Appearance.Button,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(70, 32),
                Location = new Point(230, y - 1),
            };
            cur = new Label { Text = "— °C", AutoSize = false, Size = new Size(150, 30), Location = new Point(308, y + 3) };
            gb.Controls.Add(cap);
            gb.Controls.Add(setNum);
            gb.Controls.Add(range);
            gb.Controls.Add(on);
            gb.Controls.Add(cur);
            StyleToggle(on);
        }

        static void StyleToggle(CheckBox cb)
        {
            cb.Text = cb.Checked ? "Вкл" : "Выкл";
            cb.BackColor = cb.Checked ? Color.YellowGreen : SystemColors.Control;
        }

        // 10 раз в секунду: текущая температура и уставка, которую подтвердила плата
        //---------------- Fabion: коэффициенты экструзии и скорости печати (в реальном времени) ----------------
        // Шлюз применяет их к строкам программы по мере отправки на плату (M617 — экструзия, M618 — скорость),
        // поэтому изменение действует на печать через небольшую очередь уже отправленных строк.
        TrackBar extrBar, speedBar;
        Label extrVal, speedVal;
        System.Windows.Forms.Timer factorSendTimer;
        bool extrDirty, speedDirty;

        void AddPrintFactorsPanel()
        {
            var temp = panel1.Controls["temp_gb"];
            int left = temp != null ? temp.Right + 8 : 900;
            int width = Math.Max(360, ExitBtn.Left - left - 12);
            var gb = new GroupBox
            {
                Name = "factors_gb",
                Text = "Печать, %",
                Font = new Font("Segoe UI", 11f),
                Location = new Point(left, 0),
                Size = new Size(width, panel1.Height - 4),
            };
            CreateFactorRow(gb, 22, "Экструзия", out extrBar, out extrVal);
            CreateFactorRow(gb, 62, "Скорость", out speedBar, out speedVal);
            extrBar.ValueChanged += (o, e) => { extrVal.Text = extrBar.Value + " %"; extrDirty = true; };
            speedBar.ValueChanged += (o, e) => { speedVal.Text = speedBar.Value + " %"; speedDirty = true; };
            panel1.Controls.Add(gb);

            // отправка с задержкой 0,2 с, чтобы перетаскивание не превращалось в поток команд
            factorSendTimer = new System.Windows.Forms.Timer { Interval = 200 };
            factorSendTimer.Tick += (o, e) =>
            {
                var ch = ConnectionData.Value;
                if (ch == null || !ch.client.Connected) return;
                if (extrDirty) { extrDirty = false; ch.SetExtrusionFactor(extrBar.Value); }
                if (speedDirty) { speedDirty = false; ch.SetSpeedFactor(speedBar.Value); }
            };
            factorSendTimer.Start();
        }
        void CreateFactorRow(GroupBox gb, int y, string caption, out TrackBar bar, out Label val)
        {
            var cap = new Label { Text = caption, AutoSize = false, Size = new Size(95, 30), Location = new Point(10, y + 6) };
            bar = new TrackBar
            {
                Minimum = 10, Maximum = 200, Value = 100, TickFrequency = 10, SmallChange = 1, LargeChange = 10,
                AutoSize = false, Size = new Size(gb.Width - 260, 36), Location = new Point(105, y),
            };
            val = new Label { Text = "100 %", AutoSize = false, Size = new Size(70, 30), Location = new Point(gb.Width - 150, y + 6) };
            var b = bar;
            var reset = new Button { Text = "100", Size = new Size(60, 30), Location = new Point(gb.Width - 75, y + 2) };
            reset.Click += (o, e) => b.Value = 100;
            gb.Controls.Add(cap); gb.Controls.Add(bar); gb.Controls.Add(val); gb.Controls.Add(reset);
        }

        //---------------- Fabion: строка состояния внизу окна ----------------
        // Связь со шлюзом, состояние лазеров и состояние машины. Столбики осей (X | Y | Z1 … ZOOM) не используются — скрыты.
        ToolStripStatusLabel lasersTL;
        void SetupStatusStrip()
        {
            SS_Status.Font = new Font("Segoe UI", 10f);
            int a = SS_Status.Items.IndexOf(toolStripStatusLabel3), b = SS_Status.Items.IndexOf(ZoomStatusTL);
            for (int i = a; i >= 0 && i <= b; i++) SS_Status.Items[i].Visible = false;
            lasersTL = new ToolStripStatusLabel { Text = "Лазеры: —" };
            int at = SS_Status.Items.IndexOf(IPAdressLabel) + 1;
            SS_Status.Items.Insert(at, new ToolStripStatusLabel { Text = "|" });
            SS_Status.Items.Insert(at + 1, lasersTL);
            toolStripStatusLabel2.Text = "| Состояние:";
        }
        void UpdateStatusStrip(string statusText)
        {
            var ch = ConnectionData.Value;
            if (ch == null || lasersTL == null) return;
            var st = ch.client.State;
            bool conn = ch.client.Connected;
            bool fresh = conn && (DateTime.Now - st.LastUpdate).TotalSeconds < 2;
            TSDD_Connection.Text = "Шлюз " + ch.client.Host + ":" + ch.client.Port;
            IPAdressLabel.Text = !conn ? "нет связи с сервером" : fresh ? "подключено" : "сервер работает, контроллер не подключен";
            IPAdressLabel.ForeColor = !conn ? Color.Red : fresh ? Color.Green : Color.DarkOrange;
            if (!fresh) { lasersTL.Text = "Лазеры: —"; lasersTL.BackColor = SystemColors.Control; }
            else
            {
                lasersTL.Text = "Лазер 1: " + (st.Lasers[0] ? "цел" : "ПЕРЕКРЫТ") + "   Лазер 2: " + (st.Lasers[1] ? "цел" : "ПЕРЕКРЫТ");
                lasersTL.BackColor = (st.Lasers[0] && st.Lasers[1]) ? SystemColors.Control : Color.Red;
            }
            Indicator.Text = statusText;
        }

        void UpdateTemperaturePanel()
        {
            var ch = ConnectionData.Value;
            if (syrCur == null || ch == null) return;
            if (!ch.client.Connected) { syrCur.Text = bedCur.Text = "нет связи"; return; }
            var st = ch.State;
            syrCur.Text = FormatTemp(st.Temperature, st.HasTemperatureTargets ? st.SyringeTarget : -1);
            bedCur.Text = FormatTemp(st.BedTemperature, st.HasTemperatureTargets ? st.BedTarget : -1);
        }

        static string FormatTemp(double t, double target)
        {
            var s = t.ToString("0.0") + " °C";
            if (target > 0) s += " → " + target.ToString("0.0");
            return s;
        }

        private void BTP_Load(object sender, EventArgs e)
        {
            string LogFile = Application.StartupPath + "\\Log\\Log_" + DateTime.Now.ToString("dd_MM_yyyy_HH_mm_ss") + ".log";
            Console.WriteLine(LogFile);
            //ConnectionData.fileStream = new FileStream(LogFile, FileMode.Create, FileAccess.Write);
            // ConnectionData.streamWriter = new StreamWriter(ConnectionData.fileStream);

            this.DoubleBuffered = true;
            LoadData();
            SetCommunication();
            programm_buffer = ConnectionData.Value.ACSC_BUFFER_1;
            SendDiam();


        }

        Manual_frm Manual;
        Program_frm Program;
        Auto_frm Auto;
        Diagnostics_frm Diagnostics;
        Settings_frm Settings;
        SelectDriver_frm SelectDrv;
        Printhead_frm Printhead1;

        public void ChangeFormLanguage(AvaliableLocalizations newLocalization)
        {
            Sett sett1 = new Sett();
            sett1.SetCulture(newLocalization);

            var resources = new ComponentResourceManager(typeof(Main_frm));
            CultureInfo newCultureInfo = new CultureInfo(EnumDescriptionHelper.GetEnumDescription(newLocalization));
            foreach (Control C in this.Controls)
            {
                if (C is Panel)
                {
                    foreach (Control P in C.Controls)
                    {
                        resources.ApplyResources(P, P.Name, newCultureInfo);
                    }
                }
                else
                {
                    resources.ApplyResources(C, C.Name, newCultureInfo);
                }
            }
            resources.ApplyResources(this, "$this", newCultureInfo);
            foreach (var item in SS_Status.Items.Cast<ToolStripItem>().Where(item => (item is ToolStripStatusLabel) != false))
            {
                resources.ApplyResources(item, item.Name, newCultureInfo);
            }
            TSDD_Language.Text = newCultureInfo.NativeName;

            SetCurrenLanguageButtonChecked();
        }

        private void SetCurrenLanguageButtonChecked()
        {
            foreach (ToolStripMenuItem languageButton in TSDD_Language.DropDownItems)
            {
                languageButton.Checked = (languageButton.Text == TSDD_Language.Text);
            }
        }

        private void EnglishTSMI_Click(object sender, EventArgs e)
        {
            ChangeFormLanguage(AvaliableLocalizations.English);
            Manual.ChangeFormLanguage(AvaliableLocalizations.English);
            Auto.ChangeFormLanguage(AvaliableLocalizations.English);
            Diagnostics.ChangeFormLanguage(AvaliableLocalizations.English);
            SelectDrv.ChangeFormLanguage(AvaliableLocalizations.English);
            Settings.ChangeFormLanguage(AvaliableLocalizations.English);
            //Camera1frm.ChangeFormLanguage(AvaliableLocalizations.English);

        }

        private void RussianTSMI_Click(object sender, EventArgs e)
        {
            ChangeFormLanguage(AvaliableLocalizations.Russian);
            Manual.ChangeFormLanguage(AvaliableLocalizations.Russian);
            Auto.ChangeFormLanguage(AvaliableLocalizations.Russian);
            Diagnostics.ChangeFormLanguage(AvaliableLocalizations.Russian);
            SelectDrv.ChangeFormLanguage(AvaliableLocalizations.Russian);
            Settings.ChangeFormLanguage(AvaliableLocalizations.Russian);
            //Camera1frm.ChangeFormLanguage(AvaliableLocalizations.Russian);
        }

        private void Main_frm_FormClosing(object sender, FormClosingEventArgs e)
        {

            SaveData();
        }

        private void EStopBtn_Click(object sender, EventArgs e)
        {
            if (ConnectionData.bConnected)
            {
                try
                {
                    ConnectionData.Value.KillAll();
                    ConnectionData.Value.StopBuffer(ConnectionData.Value.ACSC_NONE);
                    //string origFile =   Application.StartupPath + "\\Data\\Homing.dll";
                    //string repFile =    Application.StartupPath + "\\Data\\Homing.prg";
                    //File.Copy(origFile, repFile, true);
                }
                catch (COMException Ex)
                {
                    ErorMsg(Ex);
                }
            }
        }

        private void StartBtn_Click(object sender, EventArgs e)
        {
            ConnectionData.Value.start_program();
        }

        private void StopBtn_Click(object sender, EventArgs e)
        {
            ConnectionData.Value.pause_program();
        }

        bool PauseSignal;
        double[] SaveCoordinates;
        int Line;

        private void PauseBtn_Click(object sender, EventArgs e)
        {
            ConnectionData.Value.pause_program();
        }

        private void ResetBtn_Click(object sender, EventArgs e)
        {
            ConnectionData.Value.ClearBuffer(programm_buffer, 1, 10000);
            //string TempFile = Application.StartupPath + "\\Temp\\CNC.tmp";
            //ConnectionData.first_bit = false;
            //System.IO.File.Delete(TempFile);

        }

        private void Main_frm_FormClosed(object sender, FormClosedEventArgs e)
        {
            ConnectionData.Value.stopAutoPos();
            ConnectionData.Value?.device.sendCommand("M29");
            if (gatewayProc != null) Thread.Sleep(300);   // дать уйти последним командам
            StopGateway();   // шлюз, запущенный программой, закрывается вместе с ней
            /* try
             {

                 if (ConnectionData.Camera1 != null)
                     {
                     ConnectionData.Camera1.Close();
                     ConnectionData.Camera1.Dispose();
                     ConnectionData.Camera1 = null;
                     }

                 if (ConnectionData.Camera2 != null)
                 {
                     ConnectionData.Camera2.Close();
                     ConnectionData.Camera2.Dispose();
                     ConnectionData.Camera2 = null;
                 }


                 if (ConnectionData.bConnected)
                 {
                     ConnectionData.Value.CloseMessageBuffer();
                     ConnectionData.Value.KillAll();
                     ConnectionData.Value.StopBuffer(ConnectionData.Value.ACSC_NONE);

                     MotorStateThr.Abort();//прерываем поток
                     ConnectionData.Value.DisableAll();
                     ConnectionData.Value.CancelOperation();
                     ConnectionData.Value.CloseComm();
                 }
                 string TempFile = Application.StartupPath + "\\Temp\\CNC.tmp";
                 if (File.Exists(TempFile))
                 {
                     System.IO.File.Delete(TempFile);
                 }

                 TempFile = Application.StartupPath + "\\Temp\\Visu.tmp";

                 if (File.Exists(TempFile))
                 {
                     System.IO.File.Delete(TempFile);
                 }


                 TempFile = Application.StartupPath + "\\Temp\\Report.xlsx";

                 if (File.Exists(TempFile))
                 {
                     System.IO.File.Delete(TempFile);
                 }

                 ConnectionData.streamWriter.Close();
                 ConnectionData.fileStream.Close();
             }
             catch (Exception Ex)
             {
                 MessageBox.Show(Ex.Message);
             }*/
        }

        private void Main_frm_Shown(object sender, EventArgs e)
        {

        }

        private void FindHomeBtn_Click(object sender, EventArgs e)
        {

        }


    }
}