using MacGen;
public class clsMachine
{
    //Store all settings in this class 
    public string Name;    //file name 
    public string Description;    //file name 
    public string ProgramId;
    public string Subcall;
    //call sub 
    public string SubRepeats;
    public string SubReturn;    //return from sub 
    public string Endmain;    //End of main program 
    public string BlockSkip;    //do not process lines that start with this 
    public string Comments;    //Comments 
    public MachineType MachineType;    //lathe ,mill etc.. 
    public bool LatheMinus;    //this is for minus lathes 
    public bool HelixPitch;    //helix check box setting 
    public bool AbsArcCenter;    //Arc center chkbox 
    public int Precision;    //output precision 0.0001 
    public string Searchstring;    //a string that determines the setup record 
    public string[] Drills = new string[10];    //10 drilling cycles 0 index is the cancel code 
    public string Spheroidus;   // G05
    public string Extrusion;    // G88
    public string Suction;    // G89
    public string[] ReturnLevel = new string[2];
    public string DrillRapid;
    public string Rapid;
    public string Dwell;        // G04
    public string RapidDose;    // G11
    public string Linear;
    public string CCArc;
    public string CWArc;
    public string Incremental;
    public string Absolute;
    public string XYplane;
    public string XZplane;
    public string YZplane;
    public float[] ViewAngles = new float[3];    //Store pitch,roll,yaw 
    public string Rotary;    //Rotary axis code ABC 
    public RotaryDirection RotaryDir;    //+1 or -1 
    public Axis RotaryAxis;    //XYZ 
    public RotaryMotionType RotaryType;
    public int RotPrecision;    //output precision 0.0001 
    public float[] ViewShift = new float[3];    //Shift the view for viewing 

    public clsMachine(string name)
    {
        this.Name = name;
    }
    public clsMachine()
    {
    }

    // Fabion: настройки разбора G-кода по умолчанию — если в папке Data нет файла машины,
    // иначе окно «Программа» падает при открытии/генерации (Machine == null)
    public static clsMachine CreateFabionDefault()
    {
        var m = new clsMachine("Fabion");
        m.Description = "Fabion (по умолчанию)";
        m.ProgramId = "O";
        m.Subcall = "M98";
        m.SubRepeats = "L";
        m.SubReturn = "M99";
        m.Endmain = "M30";
        m.BlockSkip = "/";
        m.Comments = "()";
        m.MachineType = MachineType.MILL;
        m.Precision = 0;
        m.RotPrecision = 0;
        m.Searchstring = "";
        m.Drills[0] = "G80";
        for (int i = 1; i < m.Drills.Length; i++) m.Drills[i] = "";
        m.Spheroidus = "G05";
        m.Extrusion = "G88";
        m.Suction = "G89";
        m.ReturnLevel[0] = "G98";
        m.ReturnLevel[1] = "G99";
        m.DrillRapid = "R";
        m.Rapid = "G00";
        m.Dwell = "G04";
        m.RapidDose = "G11";
        m.Linear = "G01";
        m.CCArc = "G03";
        m.CWArc = "G02";
        m.Incremental = "G91";
        m.Absolute = "G90";
        m.XYplane = "G17";
        m.XZplane = "G18";
        m.YZplane = "G19";
        m.Rotary = "A";
        m.RotaryDir = RotaryDirection.CW;
        m.RotaryAxis = Axis.X;
        m.RotaryType = RotaryMotionType.BMC;
        return m;
    }
}